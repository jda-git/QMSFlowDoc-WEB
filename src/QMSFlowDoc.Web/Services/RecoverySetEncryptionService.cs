using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace QMSFlowDoc.Web.Services;

/// <summary>Applies Windows EFS to a verified recovery set before it is retained.</summary>
public static class RecoverySetEncryptionService
{
    public static void EncryptWithEfs(string recoverySetPath, string? recoveryCertificatePath = null)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("El cifrado de copias requiere un proveedor de cifrado configurado para esta plataforma.");
        }

        byte[]? recipient = null;
        if (!string.IsNullOrWhiteSpace(recoveryCertificatePath))
        {
            var bytes = File.ReadAllBytes(recoveryCertificatePath);
            // Windows EFS reports certificate thumbprints as SHA-1 identifiers, not as a signature algorithm.
            recipient = SHA1.HashData(bytes);
        }
        foreach (var file in Directory.EnumerateFiles(recoverySetPath, "*", SearchOption.AllDirectories))
        {
            File.Encrypt(file);
            if (!File.GetAttributes(file).HasFlag(FileAttributes.Encrypted))
                throw new IOException("Windows no ha cifrado un archivo del conjunto de recuperación.");
            if (recipient is not null)
            {
                AddRecoveryCertificate(file, recoveryCertificatePath!);
                if (!HasRecoveryRecipient(file, recipient))
                    throw new IOException("La copia EFS no incluye al titular del certificado de recuperación.");
            }
        }
    }

    private static void AddRecoveryCertificate(string path, string certificate)
    {
        var command = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cipher.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        command.ArgumentList.Add("/b");
        command.ArgumentList.Add("/h");
        command.ArgumentList.Add("/adduser");
        command.ArgumentList.Add("/certfile:" + certificate);
        command.ArgumentList.Add(path);
        using var cipher = Process.Start(command) ?? throw new IOException("No se pudo iniciar la protección EFS.");
        var stdout = cipher.StandardOutput.ReadToEndAsync();
        var stderr = cipher.StandardError.ReadToEndAsync();
        if (!cipher.WaitForExit(30_000))
        {
            cipher.Kill();
            throw new IOException("Se agotó el tiempo al asignar el certificado EFS de recuperación.");
        }
        Task.WhenAll(stdout, stderr).GetAwaiter().GetResult();
        if (cipher.ExitCode != 0)
            throw new IOException($"Windows no pudo añadir el certificado EFS de recuperación (código {cipher.ExitCode}).");
    }

    private static bool HasRecoveryRecipient(string path, byte[] expected)
    {
        var error = QueryUsersOnEncryptedFile(path, out var list);
        if (error != 0 || list == IntPtr.Zero)
            throw new IOException($"No se pudo comprobar la lista de destinatarios EFS (código {error}).");
        try
        {
            var entries = Marshal.PtrToStructure<CertificateHashList>(list);
            for (var i = 0u; i < entries.Count; i++)
            {
                var pointer = Marshal.ReadIntPtr(entries.Hashes, checked((int)i * IntPtr.Size));
                if (pointer == IntPtr.Zero) continue;
                var entry = Marshal.PtrToStructure<CertificateHash>(pointer);
                if (entry.Hash == IntPtr.Zero) continue;
                var blob = Marshal.PtrToStructure<HashBlob>(entry.Hash);
                if (blob.Length != expected.Length || blob.Bytes == IntPtr.Zero) continue;
                var actual = new byte[expected.Length];
                Marshal.Copy(blob.Bytes, actual, 0, actual.Length);
                if (CryptographicOperations.FixedTimeEquals(actual, expected)) return true;
            }
            return false;
        }
        finally { FreeEncryptionCertificateHashList(list); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CertificateHashList { public uint Count; public IntPtr Hashes; }
    [StructLayout(LayoutKind.Sequential)]
    private struct CertificateHash { public uint Size; public IntPtr Sid, Hash, Display; }
    [StructLayout(LayoutKind.Sequential)]
    private struct HashBlob { public uint Length; public IntPtr Bytes; }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint QueryUsersOnEncryptedFile(string path, out IntPtr users);
    [DllImport("advapi32.dll", ExactSpelling = true)]
    private static extern void FreeEncryptionCertificateHashList(IntPtr hashes);
}
