using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.HtmlRendering.Infrastructure;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using PdfSharp.Pdf.IO;
using QMSFlowDoc.Application.Services.Documents;
using QMSFlowDoc.Application.Services.Identity;
using QMSFlowDoc.Application.Services.Inventory;
using QMSFlowDoc.DocumentStorage;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Infrastructure.Services.Identity;
using QMSFlowDoc.Infrastructure.Services.Inventory;
using QMSFlowDoc.Web.Components.Pages;
using QMSFlowDoc.Web.Services;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class CocktailTests : IDisposable
{
    private const string Password = "Cocktail-QA-Only-841!";
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly DbContextOptions<QmsDbContext> options;
    private readonly QmsDbContext identity;
    private readonly UserManager<ApplicationUser> users;
    private readonly Guid actor = Guid.NewGuid(), role = Guid.NewGuid();
    private readonly Guid[] reagents = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
    private readonly Guid[] lots = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
    private readonly ClaimsPrincipal principal;
    private readonly Keys keys = new();
    private readonly Clock clock = new();
    private readonly CocktailService service;
    public CocktailTests()
    {
        connection.Open();
        options = new DbContextOptionsBuilder<QmsDbContext>().UseSqlite(connection).Options;
        identity = new(options, keys); identity.Database.EnsureCreated();
        users = new(new UserStore<ApplicationUser, ApplicationRole, QmsDbContext, Guid>(identity),
            Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(), [], [],
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        Assert.True(users.CreateAsync(new() { Id = actor, UserName = "cocktail-qa", FullName = "Preparador SIMULACRO", IsActive = true }, Password).GetAwaiter().GetResult().Succeeded);
        identity.Roles.Add(new() { Id = role, Name = "Calidad QA", NormalizedName = "CALIDAD QA" });
        identity.UserRoles.Add(new() { UserId = actor, RoleId = role });
        identity.RolePermissions.Add(new() { RoleId = role, Section = "Inventory", CanRead = true, CanCreate = true, CanEdit = true, CanApprove = true, CanPrint = true, CanDelete = true });
        for (var i = 0; i < 3; i++)
        {
            identity.Reagents.Add(new() { Id = reagents[i], Name = new[] { "CD3 QA", "CD19 QA", "Tampón QA" }[i],
                Fluorescence = new[] { "FITC", "PE", "" }[i], Status = ReagentStatus.ACTIVO, OpenShelfLifeDays = i == 0 ? 10 : null });
            identity.ReagentLots.Add(new() { Id = lots[i], ReagentId = reagents[i], LotNumber = "FUENTE-QA-" + i,
                Status = LotStatus.IN_USE, AvailableQty = 2, ReceivedQty = 2, ExpiryDate = Day.AddDays(30), ReceivedDate = Day.AddDays(-10) });
        }
        identity.SaveChanges();
        principal = new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, actor.ToString())], "QA"));
        var factory = new Factory(options, keys);
        service = new(factory, new(factory, new PermissionService(identity, null!, users)), users, new Storage(), clock);
    }
    private DateTime Day => clock.GetLocalNow().Date;
    private QmsDbContext Db() => new(options, keys);
    private async Task Change(Func<QmsDbContext, Task> mutation) { await using var db = Db(); await mutation(db); await db.SaveChangesAsync(); }
    private CocktailRecipeDefinition Definition() => new()
    {
        Name = "Cóctel B/T SIMULACRO", DefaultTests = 20, DosePerTestUl = 10, StabilityDays = 7,
        StorageConditions = "Conservación QA documentada, no uso clínico.",
        PreparationInstructions = "PNT QA: añadir tampón y componentes según orden validado.",
        StabilityAndTitrationReference = "Informe ficticio QA de titulación y estabilidad, no uso clínico",
        QualityCriteria = "QA comparación en paralelo y criterios locales documentados",
        Ingredients = reagents.Select((id, i) => new CocktailIngredient { ReagentId = id, Clone = i == 2 ? "" : "Clon QA",
            VolumePerTestUl = new decimal[] { 5, 3, 2 }[i] }).ToList()
    };
    private async Task<CocktailRecipe> Draft(CocktailRecipeDefinition? definition = null)
    {
        var id = await service.SaveRecipeAsync(principal, Guid.Empty, Guid.Empty, "MIX-QA", definition ?? Definition(), "Alta QA");
        return (await service.ReadAsync(principal)).Recipes.Single(r => r.Id == id);
    }
    private async Task<CocktailRecipe> Approved()
    {
        var recipe = await Draft();
        await service.ApproveRecipeAsync(principal, recipe.Id, recipe.RevisionToken, Password, "QA: validación local comprobada");
        return (await service.ReadAsync(principal)).Recipes.Single(r => r.Id == recipe.Id);
    }
    private CocktailPreparation Request(CocktailRecipe recipe) => new()
    {
        RecipeId = recipe.Id, RecipeToken = recipe.RevisionToken, PreparedOn = Day, ExpiresOn = Day.AddDays(5),
        Tests = 20, Location = "Nevera QA", Notes = "SIMULACRO: identidad, pipeteo, volumen y lote comprobados", VolumesAndIdentityChecked = true,
        Lots = reagents.Select((r, i) => new CocktailLotSelection { ReagentId = r, LotId = lots[i], OpenedOn = Day }).ToList()
    };
    private async Task<CocktailBatch> Prepared()
    {
        var recipe = await Approved();
        var id = await service.PrepareAsync(principal, Request(recipe), Password);
        return (await service.ReadAsync(principal)).Batches.Single(b => b.Id == id);
    }

    [Fact] public async Task PreparationScalesExactlyPreservesVialsAndNeedsQc()
    {
        var recipe = await Approved(); var request = Request(recipe); request.ExcessPercent = 10;
        var id = await service.PrepareAsync(principal, request, Password);
        var batch = (await service.ReadAsync(principal)).Batches.Single(b => b.Id == id);
        Assert.Equal(220, batch.TotalVolumeUl); Assert.Equal(22, batch.TheoreticalTests);
        Assert.Equal(new decimal[] { 44, 66, 110 }, batch.Components.Select(c => c.VolumeUl).Order().ToArray());
        Assert.Equal(CocktailBatchStatus.PENDING_QC, batch.Status);
        Assert.StartsWith("MX-", batch.LotNumber);
        Assert.All(batch.Components, c => Assert.False(string.IsNullOrWhiteSpace(c.SourceLotNumber)));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.DecideBatchAsync(principal, id, batch.RevisionToken, "USE", "QA", Password, testsUsed: 1));
        await using var db = Db();
        Assert.All(await db.ReagentLots.ToListAsync(), l => Assert.Equal(2, l.AvailableQty));
        Assert.Empty(await db.InventoryMovements.ToListAsync());
        Assert.True((await AuditChainIntegrityService.VerifyAsync(db, keys)).IsValid);
    }

    [Theory]
    [InlineData(QMSFlowDoc.Shared.Models.InventoryMovementType.OUT, -1, LotStatus.IN_USE, 1)]
    [InlineData(QMSFlowDoc.Shared.Models.InventoryMovementType.OUT, -2, LotStatus.CONSUMED, 0)]
    [InlineData(QMSFlowDoc.Shared.Models.InventoryMovementType.WASTE, -1, LotStatus.RELEASED, 1)]
    [InlineData(QMSFlowDoc.Shared.Models.InventoryMovementType.ADJUST, -1, LotStatus.RELEASED, 1)]
    public async Task ReleasedLotBecomesInUseOnlyOnConsumptionWithRemainingStock(
        QMSFlowDoc.Shared.Models.InventoryMovementType type, int quantity, LotStatus expected, int remaining)
    {
        await Change(async db => (await db.ReagentLots.SingleAsync(l => l.Id == lots[0])).Status = LotStatus.RELEASED);
        await using (var db = Db())
            Assert.True(await new InventoryService(db).AdjustStockAsync(new(reagents[0], lots[0], type, quantity, "QA", UserId: actor)));
        await using var verify = Db();
        var lot = await verify.ReagentLots.SingleAsync(l => l.Id == lots[0]);
        Assert.Equal(expected, lot.Status);
        Assert.Equal(remaining, lot.AvailableQty);
        Assert.Null(lot.OpenedDate);
        var movement = await verify.InventoryMovements.SingleAsync();
        Assert.Equal(actor, movement.UserId);
        Assert.Equal(quantity, movement.Qty);
        Assert.True((await AuditChainIntegrityService.VerifyAsync(verify, keys)).IsValid);
    }

    [Theory]
    [InlineData(-5, -1, true)]
    [InlineData(-1500, -1, true)]
    [InlineData(5, -1, false)]
    [InlineData(-5, 0, false)]
    public async Task ReleasedHistoricalLotRequiresRealConsumption(int offsetMinutes, int quantity, bool eligible)
    {
        var recipe = await Approved();
        await Change(async db =>
        {
            (await db.ReagentLots.SingleAsync(l => l.Id == lots[0])).Status = LotStatus.RELEASED;
            db.InventoryMovements.Add(new() { ReagentId = reagents[0], ReagentLotId = lots[0],
                MovementType = InventoryMovementType.OUT, Qty = quantity, Reason = "QA",
                MovedAt = clock.GetUtcNow().UtcDateTime.AddMinutes(offsetMinutes) });
        });
        var view = await service.ReadAsync(principal);
        Assert.Equal(eligible, view.ActiveLots.Any(l => l.Id == lots[0]));
        if (eligible) await service.PrepareAsync(principal, Request(recipe), Password);
        else await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.PrepareAsync(principal, Request(recipe), Password));
        await using var verify = Db();
        Assert.Equal(LotStatus.RELEASED, (await verify.ReagentLots.SingleAsync(l => l.Id == lots[0])).Status);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)] [InlineData(6)]
    public async Task InvalidLotsOrManualExpiryCannotCreateBatch(int fault)
    {
        var recipe = await Approved(); var request = Request(recipe);
        if (fault == 0) request.ExpiresOn = Day.AddDays(8);
        if (fault == 1) await Change(async db => (await db.ReagentLots.SingleAsync(l => l.Id == lots[0])).Status = LotStatus.RELEASED);
        if (fault == 2) request.Lots[0].LotId = lots[1];
        if (fault == 3) { request.Lots[0].OpenedOn = Day.AddDays(-9); request.ExpiresOn = Day.AddDays(2); }
        if (fault == 4) request.VolumesAndIdentityChecked = false;
        if (fault == 5) await Change(async db => (await db.ReagentLots.SingleAsync(l => l.Id == lots[0])).ExpiryDate = Day.AddDays(-1));
        if (fault == 6) request.Lots[0].OpenedOn = null;
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.PrepareAsync(principal, request, Password));
        await using var db = Db();
        Assert.Empty(await db.CocktailBatches.ToListAsync()); Assert.Empty(await db.CocktailBatchComponents.ToListAsync());
        Assert.All(await db.ReagentLots.ToListAsync(), l => Assert.Null(l.OpenedDate));
    }

    [Theory] [InlineData("read")] [InlineData("create")] [InlineData("approve")] [InlineData("print")]
    public async Task PermissionsAreRechecked(string op)
    {
        var recipe = await Draft();
        await Change(async db =>
        {
            var permission = await db.RolePermissions.SingleAsync();
            if (op == "read") permission.CanRead = false;
            if (op == "create") permission.CanCreate = false;
            if (op == "approve") permission.CanApprove = false;
            if (op == "print") permission.CanPrint = false;
        });
        if (op == "read") await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(principal));
        if (op == "create") await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SaveRecipeAsync(principal, Guid.Empty, Guid.Empty, "OTHER", Definition(), "QA"));
        if (op == "approve") await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ApproveRecipeAsync(principal, recipe.Id, recipe.RevisionToken, Password, "QA"));
        if (op == "print") await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ExportRecipeAsync(principal, recipe.Id));
    }

    [Fact] public async Task RecipeApprovalAndRevisionsNeverRewritePreparedSnapshot()
    {
        var old = await Approved();
        var batchId = await service.PrepareAsync(principal, Request(old), Password);
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.SaveRecipeAsync(principal, old.Id, old.RevisionToken, old.Code, Definition(), "QA"));
        var form = Definition(); form.Name = "Segunda edición QA";
        var nextId = await service.SaveRecipeAsync(principal, Guid.Empty, Guid.Empty, old.Code, form, "Revisión QA");
        var next = (await service.ReadAsync(principal)).Recipes.Single(r => r.Id == nextId);
        await service.ApproveRecipeAsync(principal, next.Id, next.RevisionToken, Password, "QA");
        var view = await service.ReadAsync(principal);
        Assert.Equal(CocktailRecipeStatus.OBSOLETE, view.Recipes.Single(r => r.Id == old.Id).Status);
        Assert.Equal(2, view.Recipes.Single(r => r.Id == nextId).Version);
        Assert.Equal("Cóctel B/T SIMULACRO", CocktailService.Definition(view.Batches.Single(b => b.Id == batchId)).Name);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => service.PrepareAsync(principal, Request(old), Password));
    }

    [Fact] public async Task QcReleaseUsageAndSourceRecallAreTraceable()
    {
        var batch = await Prepared();
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.DecideBatchAsync(principal, batch.Id, batch.RevisionToken, "RELEASE", "QA evidencia", Password));
        await service.DecideBatchAsync(principal, batch.Id, batch.RevisionToken, "RELEASE", "QA QC conforme, comparación documentada", Password, qualityPassed: true);
        var released = (await service.ReadAsync(principal)).Batches.Single();
        await service.DecideBatchAsync(principal, released.Id, released.RevisionToken, "USE", "QA 3 determinaciones, sin pacientes", Password, testsUsed: 3);
        var used = (await service.ReadAsync(principal)).Batches.Single();
        Assert.Equal(170, used.RemainingVolumeUl);
        Assert.Equal(3, used.Events.Count);
        await Change(async db => (await db.ReagentLots.SingleAsync(l => l.Id == lots[0])).Status = LotStatus.RECALLED);
        var warning = (await service.ReadAsync(principal)).Batches.Single();
        Assert.Contains("no usar", CocktailPdfService.Status(warning, Day));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.DecideBatchAsync(principal, warning.Id, warning.RevisionToken, "USE", "QA", Password, testsUsed: 1));
    }

    [Fact] public async Task DateExpiryPreventsReleaseEvenBeforeAStatusUpdate()
    {
        var batch = await Prepared();
        clock.AdvanceDays(6);
        Assert.Contains("Caducado", CocktailPdfService.Status(batch, Day));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.DecideBatchAsync(principal, batch.Id, batch.RevisionToken, "RELEASE", "QA", Password, qualityPassed: true));
    }

    [Theory] [InlineData("prepare")] [InlineData("approve")] [InlineData("release")]
    public async Task AuditSigningFailureRollsBackCocktailAndSourceOpening(string operation)
    {
        var recipe = await Draft();
        if (operation != "approve")
        {
            await service.ApproveRecipeAsync(principal, recipe.Id, recipe.RevisionToken, Password, "QA");
            recipe = (await service.ReadAsync(principal)).Recipes.Single();
        }
        Guid? batchId = null; Guid token = Guid.Empty;
        if (operation == "release")
        {
            batchId = await service.PrepareAsync(principal, Request(recipe), Password);
            token = (await service.ReadAsync(principal)).Batches.Single().RevisionToken;
        }
        keys.FailSigning = true;
        if (operation == "approve") await Assert.ThrowsAnyAsync<Exception>(() => service.ApproveRecipeAsync(principal, recipe.Id, recipe.RevisionToken, Password, "QA"));
        if (operation == "prepare") await Assert.ThrowsAnyAsync<Exception>(() => service.PrepareAsync(principal, Request(recipe), Password));
        if (operation == "release") await Assert.ThrowsAnyAsync<Exception>(() => service.DecideBatchAsync(principal, batchId!.Value, token, "RELEASE", "QA", Password, qualityPassed: true));
        keys.FailSigning = false;
        await using var db = Db();
        if (operation == "approve") Assert.Equal(CocktailRecipeStatus.DRAFT, (await db.CocktailRecipes.SingleAsync()).Status);
        if (operation == "prepare")
        {
            Assert.Empty(await db.CocktailBatches.ToListAsync());
            Assert.All(await db.ReagentLots.ToListAsync(), l => Assert.Null(l.OpenedDate));
        }
        if (operation == "release") Assert.Equal(CocktailBatchStatus.PENDING_QC, (await db.CocktailBatches.SingleAsync()).Status);
        Assert.True((await AuditChainIntegrityService.VerifyAsync(db, keys)).IsValid);
    }

    [Fact] public async Task HistoricalPreparationAndEventsCannotBeEditedOrDeleted()
    {
        var batch = await Prepared();
        await using (var db = Db())
        {
            (await db.CocktailBatches.SingleAsync()).ExpiresOn = Day.AddMonths(1);
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        }
        await using (var db = Db())
        {
            db.CocktailBatchComponents.Remove(await db.CocktailBatchComponents.FirstAsync());
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        }
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.DecideBatchAsync(principal, batch.Id, batch.RevisionToken, "VOID", "QA", Password));
    }

    [Theory] [InlineData("component")] [InlineData("missing-event")] [InlineData("volume")]
    public async Task AlteredOrMissingSourceRecordsCannotBeUsedOrPrinted(string fault)
    {
        var batch = await Prepared();
        await using var db = Db();
        var sql = fault switch
        {
            "component" => "UPDATE CocktailBatchComponents SET VolumeUl='1'",
            "missing-event" => "DELETE FROM CocktailBatchEvents",
            _ => "UPDATE CocktailBatches SET RemainingVolumeUl='999'"
        };
        await db.Database.ExecuteSqlRawAsync(sql);
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ReadAsync(principal));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.ExportBatchAsync(principal, batch.Id, true));
        await Assert.ThrowsAsync<DocumentWorkflowException>(() => service.DecideBatchAsync(principal, batch.Id, batch.RevisionToken, "RELEASE", "QA", Password, qualityPassed: true));
    }

    [Fact] public async Task DowngradeGuardWillNotDiscardARecipeDraft()
    {
        var migration = new QMSFlowDoc.Infrastructure.Migrations.AddReagentCocktails();
        var guard = Assert.Single(migration.DownOperations.OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation>());
        await using var db = Db(); await db.Database.ExecuteSqlRawAsync(guard.Sql);
        await Draft();
        await Assert.ThrowsAsync<SqliteException>(() => db.Database.ExecuteSqlRawAsync(guard.Sql));
        Assert.Single(await db.CocktailRecipes.ToListAsync());
    }

    [Fact] public async Task LabelsUseExact55By25AndNeverDropLongComposition()
    {
        var batch = await Prepared();
        for (var i = 0; i < 35; i++) batch.Components.Add(new() { ReagentName = "MONOCLONAL-SIMULACRO-LARGO-" + i, Fluorescence = "APC-Cy7" });
        var label = new CocktailPdfService().Label(batch, Day);
        using var pdf = PdfReader.Open(new MemoryStream(label), PdfDocumentOpenMode.Import);
        Assert.True(pdf.PageCount > 1);
        Assert.All(pdf.Pages.Cast<PdfSharp.Pdf.PdfPage>(), page =>
        {
            Assert.InRange(page.Width.Millimeter, 54.99, 55.01);
            Assert.InRange(page.Height.Millimeter, 24.99, 25.01);
        });
        var folder = Environment.GetEnvironmentVariable("QMS_COCKTAIL_QA_DIR") ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "artifacts"));
        Directory.CreateDirectory(folder);
        await File.WriteAllBytesAsync(Path.Combine(folder, "cocktail-label-55x25-stress.pdf"), label);
        var normal = await service.ExportBatchAsync(principal, batch.Id, true);
        await File.WriteAllBytesAsync(Path.Combine(folder, "cocktail-label-55x25.pdf"), normal);
        await File.WriteAllBytesAsync(Path.Combine(folder, "cocktail-batch.pdf"), await service.ExportBatchAsync(principal, batch.Id, false));
        var html = await service.PrintLabelAsync(principal, batch.Id);
        Assert.Contains("size: 55mm 25mm", html);
        var content = System.Net.WebUtility.HtmlDecode(html);
        Assert.Contains(batch.LotNumber, content);
        Assert.Contains("Cóctel B/T SIMULACRO", content);
        Assert.Contains("10 µL/muestra · 20 det. teóricas", content);
        Assert.Contains("Pendiente QC - no usar", content);
        await File.WriteAllTextAsync(Path.Combine(folder, "cocktail-label-55x25.html"), html);
        var htmlStress = new CocktailPdfService().PrintLabel(batch, Day);
        Assert.Equal(pdf.PageCount, htmlStress.Split("<section class=\"label\">").Length - 1);
        await File.WriteAllTextAsync(Path.Combine(folder, "cocktail-label-55x25-stress.html"), htmlStress);
        await using var db = Db();
        var print = await db.AuditLogs.SingleAsync(a => a.Action == "REQUEST_COCKTAIL_LABEL_PRINT");
        Assert.Equal("SHA-256 " + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(html))), print.Reason);
        Assert.True((await AuditChainIntegrityService.VerifyAsync(db, keys)).IsValid);
    }

    [Fact] public async Task PrintingChecksPermissionAndEncodesLabelContent()
    {
        var batch = await Prepared();
        batch.Components.Clear();
        batch.Components.Add(new() { ReagentName = "<img src=x>" });
        var html = new CocktailPdfService().PrintLabel(batch, Day);
        Assert.Contains("&lt;img src=x&gt;", html);
        Assert.DoesNotContain("<img", html);
        await Change(async db => (await db.RolePermissions.SingleAsync()).CanPrint = false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.PrintLabelAsync(principal, batch.Id));
    }

    [Fact] public async Task WebStartsWithoutCreatingDataAndRouteRequiresAuthentication()
    {
        var services = new ServiceCollection().AddLogging().AddSingleton(service)
            .AddSingleton<AuthenticationStateProvider>(new Authentication(principal)).AddSingleton<IJSRuntime>(new Js());
        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        var html = await renderer.Dispatcher.InvokeAsync(async () => System.Net.WebUtility.HtmlDecode(
            (await renderer.RenderComponentAsync<CocktailsContent>()).ToHtmlString()));
        Assert.Contains("Cócteles de reactivos", html); Assert.Contains("55 × 25 mm", html);
        Assert.DoesNotContain("Incidencia:", html);
        Assert.Single(typeof(Cocktails).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true));
        await using var db = Db(); Assert.Empty(await db.CocktailBatches.ToListAsync()); Assert.Empty(await db.AuditLogs.ToListAsync());
    }

    [Theory]
    [InlineData("", true, false)]
    [InlineData("?tab=cocktails", true, true)]
    [InlineData("?tab=cocktails", false, false)]
    public async Task InventoryRendersCocktailsOnlyInTheSelectedAuthorizedPanel(string query, bool canRead, bool showsCocktails)
    {
        if (!canRead) await Change(async db => (await db.RolePermissions.SingleAsync()).CanRead = false);
        var factory = new Factory(options, keys);
        var permissions = new PermissionService(identity, null!, users);
        var access = new ControlledRecordAccessService(factory, permissions);
        var services = new ServiceCollection().AddLogging().AddSingleton(service)
            .AddSingleton<AuthenticationStateProvider>(new Authentication(principal)).AddSingleton<IJSRuntime>(new Js())
            .AddSingleton<IInventoryService>(new InventoryService(identity))
            .AddSingleton<IPermissionService>(permissions).AddSingleton<IUserService>(new UserService(users, null!, identity))
            .AddSingleton(new InventoryPdfExportService(factory, access, new InventoryPdfRenderer(), keys))
            .AddSingleton<NavigationManager>(new InventoryNavigation(query))
            .AddSupplyValueFromQueryProvider();
        await using var provider = services.BuildServiceProvider();
        await using var renderer = new InventoryPrerenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        var inventoryPrincipal = new ClaimsPrincipal(new ClaimsIdentity(
            [new(ClaimTypes.NameIdentifier, actor.ToString()), new(ClaimTypes.Role, "Calidad QA")], "QA"));
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["Value"] = Task.FromResult(new AuthenticationState(inventoryPrincipal)),
            ["ChildContent"] = (RenderFragment)(b => { b.OpenComponent<Inventory>(0); b.CloseComponent(); })
        });
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = renderer.BeginRenderingComponent(typeof(CascadingValue<Task<AuthenticationState>>), parameters);
            await root.QuiescenceTask;
            return System.Net.WebUtility.HtmlDecode(root.ToHtmlString());
        });
        Assert.Equal(showsCocktails, html.Contains("id=\"cocktails-heading\"", StringComparison.Ordinal));
        if (canRead)
        {
            Assert.Contains("Catálogo de Reactivos", html);
            Assert.Contains("Reactivos en Activo", html);
            Assert.Contains("Cócteles de reactivos", html);
            Assert.DoesNotContain("href=\"/inventory/cocktails\"", html);
            Assert.DoesNotContain("Volver a Inventario y Reactivos", html);
            if (showsCocktails)
            {
                Assert.Contains("Lotes preparados", html);
                Assert.DoesNotContain("Incidencia:", html);
                Assert.DoesNotContain("CD3 QA", html);
            }
            else Assert.Contains("CD3 QA", html);
        }
        else Assert.Contains("Acceso No Autorizado", html);
    }

    private sealed class InventoryNavigation : NavigationManager
    {
        public InventoryNavigation(string query) => Initialize("https://localhost/", "https://localhost/inventory" + query);
    }

    private sealed class InventoryPrerenderer(IServiceProvider services, ILoggerFactory logger) : StaticHtmlRenderer(services, logger)
    {
        protected override IComponent ResolveComponentForRenderMode(Type componentType, int? parentComponentId,
            IComponentActivator componentActivator, IComponentRenderMode renderMode) =>
            renderMode is InteractiveServerRenderMode { Prerender: true }
                ? componentActivator.CreateInstance(componentType)
                : throw new NotSupportedException("Este renderizador de pruebas solo admite componentes prerenderizados en el servidor.");
    }

    private sealed class Clock : TimeProvider
    {
        private DateTimeOffset now = new(2030, 6, 10, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => now;
        public void AdvanceDays(int days) => now = now.AddDays(days);
    }
    private sealed class Keys : IAuditIntegrityKeyProvider
    {
        public bool FailSigning;
        public byte[] PrimaryKey => FailSigning ? throw new InvalidOperationException("QA signing failure") : Enumerable.Repeat((byte)95, 32).ToArray();
        public IReadOnlyList<byte[]> VerificationKeys => [Enumerable.Repeat((byte)95, 32).ToArray()];
    }
    private sealed class Factory(DbContextOptions<QmsDbContext> options, Keys keys) : IDbContextFactory<QmsDbContext> { public QmsDbContext CreateDbContext() => new(options, keys); }
    private sealed class Authentication(ClaimsPrincipal p) : AuthenticationStateProvider { public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(p)); }
    private sealed class Js : IJSRuntime
    {
        public ValueTask<T> InvokeAsync<T>(string id, object?[]? args) => ValueTask.FromResult(default(T)!);
        public ValueTask<T> InvokeAsync<T>(string id, CancellationToken ct, object?[]? args) => ValueTask.FromResult(default(T)!);
    }
    private sealed class Storage : IDocumentStorageService
    {
        public Task<Stream> ReadFileAsync(string p, CancellationToken ct = default) => Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes("%PDF-QA")));
        public Task<DocumentStorageResult> SaveFileAsync(Stream s, string f, string sub, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> ArchiveFileAsync(string p, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> FileExistsAsync(string p, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<string> CalculateHashAsync(string p, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<string> CopyToLocalTempAsync(string p, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<FileMetadata?> GetMetadataAsync(string p, CancellationToken ct = default) => throw new NotSupportedException();
        public Task CreateFolderStructureAsync(CancellationToken ct = default) => throw new NotSupportedException();
    }
    public void Dispose() { users.Dispose(); identity.Dispose(); connection.Dispose(); }
}
