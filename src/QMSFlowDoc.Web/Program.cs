using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Web.Components;
using QMSFlowDoc.Web.Services;
#if QMS_SERVER_RELEASE
using Microsoft.Extensions.Hosting.WindowsServices;

var (installed, initialize, hostArguments) = ManagedServerInstallation.Parse(args);
var builder = installed is null
    ? WebApplication.CreateBuilder(hostArguments)
    : WebApplication.CreateBuilder(new WebApplicationOptions
    {
        Args = hostArguments, ContentRootPath = AppContext.BaseDirectory, EnvironmentName = Environments.Production
    });
if (installed is not null)
{
    installed.Configure(builder, initialize);
    if (!initialize)
        builder.Host.UseWindowsService(o => o.ServiceName = installed.ServiceName);
}
#else
var builder = WebApplication.CreateBuilder(args);
#endif

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();
#if QMS_SERVER_RELEASE
if (installed is not null && !initialize && OperatingSystem.IsWindows())
    builder.Logging.AddEventLog();
#endif

// Add services to the container.
var connectionStringRaw = builder.Configuration.GetConnectionString("DefaultConnection") 
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
var connectionString = ResolvePortableConnectionString(connectionStringRaw);

await PendingRestoreService.ApplyPendingRestoreAsync(builder.Configuration);
await SqliteOperationalPolicy.VerifyAndConfigureAsync(connectionString);

builder.Services.AddDbContext<QmsDbContext>(options =>
    options.UseSqlite(connectionString, b => b.MigrationsAssembly("QMSFlowDoc.Infrastructure")));
builder.Services.AddDbContextFactory<QmsDbContext>(options =>
    options.UseSqlite(connectionString, b => b.MigrationsAssembly("QMSFlowDoc.Infrastructure")), ServiceLifetime.Scoped);
builder.Services.AddSingleton<IAuditIntegrityKeyProvider, AuditIntegrityKeyProvider>();

// Identity Configuration
builder.Services.AddIdentity<ApplicationUser, ApplicationRole>(options => {
    // ISO 15189 §4.2 - Política de contraseñas robusta
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;

    // ISO 15189 §7.6 - Bloqueo por intentos fallidos
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;
})
.AddEntityFrameworkStores<QmsDbContext>()
.AddDefaultTokenProviders();

builder.Services.AddScoped<IPasswordHasher<ApplicationUser>, QMSFlowDoc.Web.Security.MigrationPasswordHasher>();

// Document Storage and Document Management Services
var documentStorageConfig = builder.Configuration.GetSection("DocumentStorage");
var rootPathConfig = documentStorageConfig["RootPath"] ?? throw new InvalidOperationException("DocumentStorage:RootPath not configured.");
var rootPath = ResolvePortablePath(rootPathConfig);
var dataProtectionKeysPath = ResolvePortablePath(builder.Configuration["DataProtection:KeysPath"]
    ?? Path.Combine(rootPath, "DataProtection-Keys"));

// DPAPI is the configured key-at-rest protection. Never fall back to unprotected or ephemeral keys.
if (!OperatingSystem.IsWindows())
    throw new PlatformNotSupportedException("Esta configuración de QMSFlowDoc protege las claves con DPAPI y requiere Windows. No se inicia sin protección persistente de claves.");

try
{
    Directory.CreateDirectory(dataProtectionKeysPath);
    builder.Services.AddDataProtection()
        .SetApplicationName("QMSFlowDoc")
        .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath))
        .ProtectKeysWithDpapi();
}
catch (Exception ex)
{
    Console.Error.WriteLine($"No se puede utilizar el almacén persistente DataProtection '{dataProtectionKeysPath}': {ex.Message}. Se cancela el arranque; no se utilizan claves efímeras ni sin protección.");
    throw new InvalidOperationException("No se puede iniciar QMSFlowDoc sin un almacén persistente de claves de protección de datos.", ex);
}

builder.Services.AddSingleton<QMSFlowDoc.DocumentStorage.IDocumentStorageService>(sp =>
    new QMSFlowDoc.DocumentStorage.CentralDocumentStorageService(rootPath, sp.GetRequiredService<ILogger<QMSFlowDoc.DocumentStorage.CentralDocumentStorageService>>()));

builder.Services.AddSingleton<IRecoveryBackupCoordinator, RecoveryBackupCoordinator>();
builder.Services.AddHostedService<RecoveryBackupWorker>();

builder.Services.AddSingleton<QMSFlowDoc.Application.Services.Documents.IPdfWatermarkService, QMSFlowDoc.Infrastructure.Services.Documents.PdfWatermarkService>();
builder.Services.AddScoped<QMSFlowDoc.Application.Services.Folders.IFolderService, QMSFlowDoc.Infrastructure.Services.Folders.FolderService>();
builder.Services.AddScoped<QMSFlowDoc.Application.Services.Documents.IDocumentService, QMSFlowDoc.Infrastructure.Services.Documents.DocumentService>();
builder.Services.AddScoped<QMSFlowDoc.Application.Services.Inventory.IInventoryService, QMSFlowDoc.Infrastructure.Services.Inventory.InventoryService>();
builder.Services.AddScoped<QMSFlowDoc.Application.Services.Staff.IStaffService, QMSFlowDoc.Infrastructure.Services.Staff.StaffService>();
builder.Services.AddScoped<IStaffPdfRenderer,StaffPdfRenderer>();
builder.Services.AddScoped<StaffPdfExportService>();
builder.Services.AddScoped<IInventoryPdfRenderer, InventoryPdfRenderer>();
builder.Services.AddScoped<InventoryPdfExportService>();
builder.Services.AddScoped<IEquipmentPdfRenderer,EquipmentPdfRenderer>();
builder.Services.AddScoped<EquipmentPdfExportService>();
builder.Services.AddScoped<IQualityPdfRenderer, QualityPdfRenderer>();
builder.Services.AddScoped<QualityPdfExportService>();
builder.Services.AddScoped<IComplaintPdfRenderer, ComplaintPdfRenderer>();
builder.Services.AddScoped<ComplaintPdfExportService>();
builder.Services.AddScoped<IAuditExportRenderer, AuditExportRenderer>();
builder.Services.AddScoped<AuditExportService>();
builder.Services.AddScoped<IIndicatorPdfRenderer, IndicatorPdfRenderer>();
builder.Services.AddScoped<IndicatorPdfExportService>();
builder.Services.AddScoped<IRiskPdfRenderer, RiskPdfRenderer>();
builder.Services.AddScoped<RiskPdfExportService>();
builder.Services.AddScoped<AmfeService>();
builder.Services.AddScoped<IInternalAuditPdfRenderer, InternalAuditPdfRenderer>();
builder.Services.AddScoped<InternalAuditPdfExportService>();
builder.Services.AddScoped<IManagementReviewPdfRenderer, ManagementReviewPdfRenderer>();
builder.Services.AddScoped<ManagementReviewPdfExportService>();
builder.Services.AddScoped<IDocumentCataloguePdfRenderer, DocumentCataloguePdfRenderer>();
builder.Services.AddScoped<DocumentCataloguePdfExportService>();
builder.Services.AddScoped<IMethodPdfRenderer, MethodPdfRenderer>();
builder.Services.AddScoped<MethodPdfExportService>();
builder.Services.AddScoped<IIqcPdfRenderer, IqcPdfRenderer>();
builder.Services.AddScoped<IqcPdfExportService>();
builder.Services.AddScoped<IEqaPdfRenderer, EqaPdfRenderer>();
builder.Services.AddScoped<EqaPdfExportService>();
builder.Services.AddScoped<QMSFlowDoc.Application.Services.Identity.IUserService, QMSFlowDoc.Infrastructure.Services.Identity.UserService>();
builder.Services.AddScoped<QMSFlowDoc.Application.Services.Identity.IPermissionService, QMSFlowDoc.Infrastructure.Services.Identity.PermissionService>();
builder.Services.AddScoped<QMSFlowDoc.Application.Services.Quality.IQualityService, QMSFlowDoc.Infrastructure.Services.Quality.QualityService>();
builder.Services.AddScoped<QMSFlowDoc.Application.Services.Equipment.IEquipmentService, QMSFlowDoc.Infrastructure.Services.Equipment.EquipmentService>();
builder.Services.AddScoped<QMSFlowDoc.Application.Services.EQA.IEQAService, QMSFlowDoc.Infrastructure.Services.EQA.EQAService>();
builder.Services.AddScoped<QMSFlowDoc.Infrastructure.Services.Environmental.EnvironmentalImportService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.EnvironmentalPdfReportService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.IEnvironmentalExportRenderer, QMSFlowDoc.Web.Services.EnvironmentalExportRenderer>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.EnvironmentalExportService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.IOperationalMetricsRenderer, QMSFlowDoc.Web.Services.OperationalMetricsRenderer>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.OperationalMetricsService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.IIndicatorConcordanceRenderer, QMSFlowDoc.Web.Services.IndicatorConcordanceRenderer>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.IndicatorConcordanceService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.IEqaIndicatorRenderer, QMSFlowDoc.Web.Services.EqaIndicatorRenderer>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.EqaIndicatorService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.EqaCoverageService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.EqaRoundReviewService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.CapaPlanService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.CapaFollowupService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.CapaCoverageService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.CapaPreparationService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.CriticalActivityService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ServiceCalendarService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ServiceDisruptionService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ContinuityDrillService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.DrillEvaluationService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ContinuityFollowupService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ContingencyRecoveryService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ContinuityReconciliationService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ContinuityIndicatorService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ServiceAvailabilityService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.CriticalCoverageService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.CapaIndicatorService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.IndicatorSourceContractService>();
builder.Services.AddSingleton<QMSFlowDoc.Web.Services.IMiniLisPdfTextReader,QMSFlowDoc.Web.Services.MiniLisPdfTextReader>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.MiniLisPackageParser>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.MiniLisPackageService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.MiniLisIndicatorReviewService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ManualIndicatorService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<QMSFlowDoc.Web.Services.IIqcSessionRenderer, QMSFlowDoc.Web.Services.IqcSessionRenderer>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.IqcSessionService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ContingencyPdfReportService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ContingencyRecordService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ControlledRecordAccessService>();
builder.Services.AddScoped<StorageLocationCatalogService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ControlledCopyService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ControlledCopyPdfService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.DocumentReviewService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.DocumentReviewPdfService>();
builder.Services.AddScoped<DocumentReadingService>();
builder.Services.AddScoped<DocumentReadingPdfService>();
builder.Services.AddScoped<DocumentPublicationService>();
builder.Services.AddScoped<DocumentPublicationPdfService>();
builder.Services.AddScoped<ExternalDocumentService>();
builder.Services.AddScoped<ExternalDocumentPdfService>();
builder.Services.AddScoped<RetentionService>();
builder.Services.AddScoped<RetentionPdfService>();
builder.Services.AddScoped<SupplierQualificationService>();
builder.Services.AddScoped<SupplierQualificationPdfService>();
builder.Services.AddScoped<CocktailService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.OrganizationAssignmentService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.OrganizationAssignmentPdfService>();
builder.Services.AddScoped<OrganizationPeriodicReviewService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ProcessMapService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ProcessMapPdfService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.PortfolioRecordService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.PortfolioPdfService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ImpartialityCaseService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.ImpartialityPdfService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.SecondaryUseService>();
builder.Services.AddScoped<QMSFlowDoc.Web.Services.SecondaryUsePdfService>();

builder.Services.ConfigureApplicationCookie(options => {
    options.LoginPath = "/login";
    options.LogoutPath = "/account/logout";
    options.AccessDeniedPath = "/login";
    options.Cookie.Name = "QMSFlowDoc.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("login", limiter =>
    {
        limiter.PermitLimit = 10;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
        limiter.AutoReplenishment = true;
    });
});

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddControllersWithViews();

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthorization(options =>
{
    // Authentication is required unless an endpoint explicitly opts out.
    options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
#if QMS_SERVER_RELEASE
    if (installed is not { SharedHost: true })
#endif
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseAntiforgery();

app.MapStaticAssets().AllowAnonymous();
app.MapControllers();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();
#if QMS_SERVER_RELEASE
if (installed is not null)
    app.MapGet("/health/installation", () => Results.Text("QMSFlowDoc/ready")).AllowAnonymous();
#endif

// Seed Database
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
#if QMS_SERVER_RELEASE
        await QMSFlowDoc.Infrastructure.Seed.DbInitializer.SeedIdentityAsync(services, installed is not null);
        if (initialize)
            await ManagedServerInstallation.CreateAdministratorAsync(services);
        if (installed is not null && !await services.GetRequiredService<QmsDbContext>().Users.AnyAsync())
            throw new InvalidOperationException("La instalación no ha creado el administrador inicial. No se abrirá el acceso web.");
#else
        await QMSFlowDoc.Infrastructure.Seed.DbInitializer.SeedIdentityAsync(services);
#endif
        var auditVerification = await AuditChainIntegrityService.VerifyAsync(
            services.GetRequiredService<QmsDbContext>(),
            services.GetRequiredService<IAuditIntegrityKeyProvider>());
        if (!auditVerification.IsValid)
        {
            throw new InvalidOperationException($"La integridad de la auditoría no es válida: {auditVerification.Error}");
        }

        if (auditVerification.UnprotectedLegacyEntries > 0)
        {
            var logger = services.GetRequiredService<ILogger<Program>>();
            logger.LogWarning(
                "There are {LegacyAuditCount} audit entries created before integrity hashing was enabled.",
                auditVerification.UnprotectedLegacyEntries);
        }
        if (auditVerification.RecoveredHistoricalEntries > 0)
            services.GetRequiredService<ILogger<Program>>().LogWarning("Audit recovery {RecoveryId}: {OriginalCount} original events preserved under an externally authenticated checkpoint. Historical ordering incident remains documented.", auditVerification.RecoveryId, auditVerification.RecoveredHistoricalEntries);
#if QMS_SERVER_RELEASE
        if (initialize) return;
        if (installed is not null) await installed.VerifyFirstRecoverySetAsync(services);
#endif
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogCritical(ex, "An error occurred while migrating or seeding the database.");
        throw;
    }
}

await app.RunAsync();

#pragma warning disable CS8321 // Local function is declared but never used
string ResolvePortableConnectionString(string connStr)
{
    try
    {
        var connBuilder = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connStr);
        if (!string.IsNullOrWhiteSpace(connBuilder.DataSource) && connBuilder.DataSource != ":memory:")
        {
            connBuilder.DataSource = ResolvePortablePath(connBuilder.DataSource);
            connBuilder.DefaultTimeout = 10;
            connBuilder.Pooling = true;
            connBuilder.ForeignKeys = true;
            return connBuilder.ToString();
        }
    }
    catch
    {
        // Fallback to original
    }
    return connStr;
}

string ResolvePortablePath(string configuredPath)
{
    return PortablePathResolver.Resolve(configuredPath);
}
#pragma warning restore CS8321
