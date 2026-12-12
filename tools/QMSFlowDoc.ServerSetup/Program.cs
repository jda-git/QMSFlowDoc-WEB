using System.ComponentModel.DataAnnotations;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace QMSFlowDoc.ServerSetup;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
        {
            MessageBox.Show("Ejecute el instalador con permisos de administrador de Windows.", "QMSFlowDoc");
            return;
        }
        if (RuntimeInformation.OSArchitecture != Architecture.X64 || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19045))
        {
            MessageBox.Show("Se requiere Windows x64. En Windows 10, la versión mínima para el piloto es 22H2 (19045).", "QMSFlowDoc");
            return;
        }
        Application.Run(new SetupForm());
    }
}

internal sealed class SetupForm : Form
{
    private readonly TextBox host = new() { Text = Environment.MachineName.ToLowerInvariant(), MaxLength = 253 };
    private readonly NumericUpDown port = new() { Minimum = 1024, Maximum = 65535 };
    private readonly CheckBox shared = new() { Text = "El nombre ya se usa para MiniLIS u otra web", Checked = true, AutoSize = true };
    private readonly TextBox user = new() { MaxLength = 64 };
    private readonly TextBox name = new() { MaxLength = 150 };
    private readonly TextBox email = new() { MaxLength = 254 };
    private readonly TextBox password = SecretBox();
    private readonly TextBox confirmation = SecretBox();
    private readonly TextBox pfx = new() { ReadOnly = true };
    private readonly TextBox pfxPassword = SecretBox();
    private readonly TextBox custody = new() { ReadOnly = true };
    private readonly TextBox recoveryPassword = SecretBox();
    private readonly TextBox recoveryConfirmation = SecretBox();
    private readonly CheckBox acceptPilot = new() { AutoSize = true, Text = "Confirmo uso temporal y parches ESU vigentes (Windows 10 Pro)." };
    private readonly Button install = new() { Text = "Instalar QMS", AutoSize = true };
    private readonly Label status = new() { AutoSize = true, MaximumSize = new Size(635, 0) };
    private readonly TableLayoutPanel form = new() { AutoSize = true, ColumnCount = 3, Padding = new Padding(16), Dock = DockStyle.Top };
    private bool running;

    public SetupForm()
    {
        Text = "Instalador de QMSFlowDoc · Servidor";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(720, 650);
        Size = new Size(760, 850);
        AutoScaleMode = AutoScaleMode.Dpi;
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        Controls.Add(scroll);
        scroll.Controls.Add(form);
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        Section("QMSFlowDoc · instalación nueva");
        Note("MiniLIS queda intacto. QMS se ejecutará como servicio de Windows y solo en el puerto HTTPS elegido. El instalador no cambia DNS ni la confianza de otros equipos.");
        Row("Nombre HTTPS de QMS", host);
        Row("Puerto HTTPS", port, Button("Buscar libre", () =>
        {
            try { port.Value = Deployment.FindPort(); }
            catch (Exception ex) { status.Text = ex.Message; }
        }));
        NoteControl(shared);
        Section("Primer administrador de QMS");
        Row("Usuario", user);
        Row("Nombre completo", name);
        Row("Correo", email);
        Row("Contraseña (≥ 12)", password);
        Row("Repetir contraseña", confirmation);
        Note("Use mayúsculas, minúsculas, números y símbolos. No se guardará la contraseña en el registro ni en archivos de instalación.");
        Section("Certificado HTTPS");
        Row("PFX institucional (opcional)", pfx, Button("Elegir…", ChoosePfx));
        Row("Contraseña del PFX", pfxPassword, Button("Quitar PFX", () => { pfx.Clear(); pfxPassword.Clear(); }));
        Note("Si no selecciona un PFX, se genera un certificado autofirmado. La parte pública se exporta para que Informática la instale en los clientes autorizados. No acepte avisos en el navegador.");
        Section("Custodia de la recuperación");
        Row("Carpeta de custodia", custody, Button("Elegir…", ChooseCustody));
        Row("Contraseña del PFX EFS", recoveryPassword);
        Row("Repetir contraseña EFS", recoveryConfirmation);
        Note("Use una contraseña distinta (≥ 16 caracteres). Se creará una carpeta restringida con el PFX EFS y una copia de la clave HMAC. Traslade esa carpeta a custodia protegida, separada de las copias y del servidor.");
        acceptPilot.Visible = !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);
        NoteControl(acceptPilot);
        NoteControl(install);
        NoteControl(status);
        install.Click += async (_, _) => await InstallAsync();
        FormClosing += (_, e) => { if (running) e.Cancel = true; };
        try { port.Value = Deployment.FindPort(); }
        catch (Exception ex) { port.Value = 7130; status.Text = ex.Message; }
    }

    private async Task InstallAsync()
    {
        try
        {
            var configuration = new InstallInput(host.Text.Trim().ToLowerInvariant(), (int)port.Value, shared.Checked,
                user.Text.Trim(), name.Text.Trim(), email.Text.Trim(), password.Text, pfx.Text, pfxPassword.Text,
                custody.Text, recoveryPassword.Text);
            if (acceptPilot.Visible && !acceptPilot.Checked)
                throw new ArgumentException("Confirme el uso temporal de Windows 10 y compruebe que tiene ESU vigente.");
            if (confirmation.Text != configuration.Password || recoveryConfirmation.Text != configuration.RecoveryPassword)
                throw new ArgumentException("Las confirmaciones de contraseña no coinciden.");
            if (!new EmailAddressAttribute().IsValid(configuration.Email))
                throw new ArgumentException("Indique un correo válido para el administrador.");
            configuration.Validate();
            running = true;
            form.Enabled = false;
            var progress = new Progress<string>(message => status.Text = message);
            var result = await Task.Run(() => Deployment.Install(configuration, progress));
            password.Clear(); confirmation.Clear(); pfxPassword.Clear(); recoveryPassword.Clear(); recoveryConfirmation.Clear();
            MessageBox.Show(this, $"Servicio automático instalado y comprobado.\n\n{result.Url}\n\n" +
                $"Custodia: {result.Custody}\n" +
                "Si el certificado es autofirmado, distribuya solo la parte pública antes de acceder desde otros equipos. " +
                "Compruebe la restauración en otro Windows y configure un destino externo para copias.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            running = false;
            Close();
        }
        catch (Exception ex)
        {
            status.Text = ex.Message;
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { running = false; if (!IsDisposed) form.Enabled = true; }
    }

    private void ChoosePfx()
    {
        using var dialog = new OpenFileDialog { Filter = "Certificados con clave privada (*.pfx;*.p12)|*.pfx;*.p12", CheckFileExists = true };
        if (dialog.ShowDialog(this) == DialogResult.OK) pfx.Text = dialog.FileName;
    }

    private void ChooseCustody()
    {
        using var dialog = new FolderBrowserDialog { Description = "Seleccione una ubicación NTFS protegida para la custodia, fuera de las copias de QMS." };
        if (dialog.ShowDialog(this) == DialogResult.OK) custody.Text = dialog.SelectedPath;
    }

    private static TextBox SecretBox() => new() { UseSystemPasswordChar = true, MaxLength = 128 };
    private static Button Button(string caption, Action action)
    {
        var button = new Button { Text = caption, AutoSize = true };
        button.Click += (_, _) => action();
        return button;
    }
    private void Section(string text) => NoteControl(new Label
    {
        Text = text, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 12, 3, 4)
    });
    private void Note(string text) => NoteControl(new Label { Text = text, MaximumSize = new Size(625, 0), AutoSize = true });
    private void NoteControl(Control control)
    {
        var index = form.RowCount++;
        form.Controls.Add(control, 0, index);
        form.SetColumnSpan(control, 3);
    }
    private void Row(string label, Control input, Control? action = null)
    {
        var index = form.RowCount++;
        form.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, index);
        input.Dock = DockStyle.Fill;
        form.Controls.Add(input, 1, index);
        if (action is not null) form.Controls.Add(action, 2, index);
    }
}
