using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Domain.Identity;
using QMSFlowDoc.Infrastructure.Auditing;

namespace QMSFlowDoc.Infrastructure.Persistence
{
    public class QmsDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
    {
        public static readonly System.Threading.SemaphoreSlim AuditWriteLock = new System.Threading.SemaphoreSlim(1, 1);

        private readonly IAuditIntegrityKeyProvider? _auditIntegrityKeyProvider;

        public QmsDbContext(DbContextOptions<QmsDbContext> options, IAuditIntegrityKeyProvider? auditIntegrityKeyProvider = null)
            : base(options) => _auditIntegrityKeyProvider = auditIntegrityKeyProvider;

        // ── Documents ──
        public DbSet<Document> Documents => Set<Document>();
        public DbSet<DocumentVersion> DocumentVersions => Set<DocumentVersion>();
        public DbSet<DocumentType> DocumentTypes => Set<DocumentType>();
        public DbSet<Folder> Folders => Set<Folder>();
        public DbSet<ControlledCopy> ControlledCopies => Set<ControlledCopy>();
        public DbSet<ControlledCopyReview> ControlledCopyReviews => Set<ControlledCopyReview>();
        public DbSet<DocumentReviewRecord> DocumentReviewRecords => Set<DocumentReviewRecord>();
        public DbSet<DocumentReviewAction> DocumentReviewActions => Set<DocumentReviewAction>();

        // ── Equipment ──
        public DbSet<Equipment> Equipments => Set<Equipment>();
        public DbSet<MaintenancePlan> MaintenancePlans => Set<MaintenancePlan>();
        public DbSet<MaintenanceEvent> MaintenanceEvents => Set<MaintenanceEvent>();
        public DbSet<EquipmentHistory> EquipmentHistory => Set<EquipmentHistory>();
        public DbSet<EquipmentFunctionalQC> EquipmentFunctionalQC => Set<EquipmentFunctionalQC>();
        public DbSet<EquipmentAcceptance> EquipmentAcceptances => Set<EquipmentAcceptance>();
        public DbSet<EquipmentCalibrationPlan> EquipmentCalibrationPlans => Set<EquipmentCalibrationPlan>();
        public DbSet<EquipmentCalibrationRecord> EquipmentCalibrationRecords => Set<EquipmentCalibrationRecord>();
        public DbSet<EquipmentRepairRecord> EquipmentRepairRecords => Set<EquipmentRepairRecord>();
        public DbSet<EquipmentIncident> EquipmentIncidents => Set<EquipmentIncident>();
        public DbSet<EquipmentImpactAssessment> EquipmentImpactAssessments => Set<EquipmentImpactAssessment>();
        public DbSet<EquipmentDecommission> EquipmentDecommissions => Set<EquipmentDecommission>();
        public DbSet<EquipmentAlert> EquipmentAlerts => Set<EquipmentAlert>();
        public DbSet<EquipmentStatusHistory> EquipmentStatusHistories => Set<EquipmentStatusHistory>();
        public DbSet<EquipmentIndicatorSnapshot> EquipmentIndicatorSnapshots => Set<EquipmentIndicatorSnapshot>();

        // ── Inventory & Suppliers ──
        public DbSet<Reagent> Reagents => Set<Reagent>();
        public DbSet<ReagentLot> ReagentLots => Set<ReagentLot>();
        public DbSet<StorageLocation> StorageLocations => Set<StorageLocation>();
        public DbSet<InventoryMovement> InventoryMovements => Set<InventoryMovement>();
        public DbSet<AmfeRecord> AmfeRecords => Set<AmfeRecord>();
        public DbSet<AmfeRevision> AmfeRevisions => Set<AmfeRevision>();
        public DbSet<ReagentType> ReagentTypes => Set<ReagentType>();
        public DbSet<Supplier> Suppliers => Set<Supplier>();
        public DbSet<SupplierEvaluation> SupplierEvaluations => Set<SupplierEvaluation>();
        public DbSet<CocktailRecipe> CocktailRecipes => Set<CocktailRecipe>();
        public DbSet<CocktailBatch> CocktailBatches => Set<CocktailBatch>();
        public DbSet<CocktailBatchComponent> CocktailBatchComponents => Set<CocktailBatchComponent>();
        public DbSet<CocktailBatchEvent> CocktailBatchEvents => Set<CocktailBatchEvent>();
        public DbSet<SupplierQualificationScope> SupplierQualificationScopes => Set<SupplierQualificationScope>();
        public DbSet<SupplierQualification> SupplierQualifications => Set<SupplierQualification>();
        public DbSet<SupplierQualificationAction> SupplierQualificationActions => Set<SupplierQualificationAction>();

        // ── Staff & Competencies ──
        public DbSet<StaffProfile> StaffProfiles => Set<StaffProfile>();
        public DbSet<OrganizationAssignment> OrganizationAssignments => Set<OrganizationAssignment>();
        public DbSet<OrganizationPeriodicReview> OrganizationPeriodicReviews => Set<OrganizationPeriodicReview>();
        public DbSet<StaffTraining> StaffTrainings => Set<StaffTraining>();
        public DbSet<TrainingActivity> TrainingActivities => Set<TrainingActivity>();
        public DbSet<TrainingTypeCatalog> TrainingTypeCatalogs => Set<TrainingTypeCatalog>();
        public DbSet<CompetencyCatalog> CompetencyCatalogs => Set<CompetencyCatalog>();
        public DbSet<CompetencyEvalTemplate> CompetencyEvalTemplates => Set<CompetencyEvalTemplate>();
        public DbSet<CompetencyAssessmentMethod> CompetencyAssessmentMethods => Set<CompetencyAssessmentMethod>();
        public DbSet<CompetencyEvaluation> CompetencyEvaluations => Set<CompetencyEvaluation>();
        public DbSet<StaffCompetencyStatus> StaffCompetencyStatuses => Set<StaffCompetencyStatus>();
        public DbSet<Competency> CompetenciesLegacy => Set<Competency>();

        // ── Authorizations ──
        public DbSet<AuthorizationCatalog> AuthorizationCatalogs => Set<AuthorizationCatalog>();
        public DbSet<AuthorizationRequiredCompetency> AuthorizationRequiredCompetencies => Set<AuthorizationRequiredCompetency>();
        public DbSet<StaffAuthorization> StaffAuthorizations => Set<StaffAuthorization>();

        // ── Quality ──
        public DbSet<Nonconformity> Nonconformities => Set<Nonconformity>();
        public DbSet<CapaAction> CapaActions => Set<CapaAction>();
        public DbSet<CapaPlanRecord> CapaPlanRecords => Set<CapaPlanRecord>();
        public DbSet<CapaPlanEntry> CapaPlanEntries => Set<CapaPlanEntry>();
        public DbSet<CapaCoverageRecord> CapaCoverageRecords => Set<CapaCoverageRecord>();
        public DbSet<CapaCoverageEntry> CapaCoverageEntries => Set<CapaCoverageEntry>();
        public DbSet<CriticalActivityRecord> CriticalActivityRecords => Set<CriticalActivityRecord>();
        public DbSet<CriticalActivityEntry> CriticalActivityEntries => Set<CriticalActivityEntry>();
        public DbSet<ServiceCalendarRecord> ServiceCalendarRecords => Set<ServiceCalendarRecord>();
        public DbSet<ServiceCalendarEntry> ServiceCalendarEntries => Set<ServiceCalendarEntry>();
        public DbSet<ServiceDisruptionRecord> ServiceDisruptionRecords => Set<ServiceDisruptionRecord>();
        public DbSet<ServiceDisruptionEntry> ServiceDisruptionEntries => Set<ServiceDisruptionEntry>();
        public DbSet<ContinuityDrillRecord> ContinuityDrillRecords => Set<ContinuityDrillRecord>();
        public DbSet<ContinuityDrillEntry> ContinuityDrillEntries => Set<ContinuityDrillEntry>();
        public DbSet<ContinuityDrillEvaluation> ContinuityDrillEvaluations => Set<ContinuityDrillEvaluation>();
        public DbSet<ContinuityDrillEvaluationEntry> ContinuityDrillEvaluationEntries => Set<ContinuityDrillEvaluationEntry>();
        public DbSet<ContingencyFollowupRecord> ContingencyFollowupRecords => Set<ContingencyFollowupRecord>();
        public DbSet<ContingencyFollowupEntry> ContingencyFollowupEntries => Set<ContingencyFollowupEntry>();
        public DbSet<ContingencyRecoveryRecord> ContingencyRecoveryRecords => Set<ContingencyRecoveryRecord>();
        public DbSet<ContingencyRecoveryEntry> ContingencyRecoveryEntries => Set<ContingencyRecoveryEntry>();
        public DbSet<ContinuityReconciliation> ContinuityReconciliations => Set<ContinuityReconciliation>();
        public DbSet<ContinuityReconciliationEntry> ContinuityReconciliationEntries => Set<ContinuityReconciliationEntry>();
        public DbSet<ContinuityIndicatorCalculation> ContinuityIndicatorCalculations => Set<ContinuityIndicatorCalculation>();
        public DbSet<ServiceAvailabilityCalculation> ServiceAvailabilityCalculations => Set<ServiceAvailabilityCalculation>();
        public DbSet<CriticalCoverageCalculation> CriticalCoverageCalculations => Set<CriticalCoverageCalculation>();
        public DbSet<CapaIndicatorCalculation> CapaIndicatorCalculations => Set<CapaIndicatorCalculation>();
        public DbSet<IndicatorSourceContractEntry> IndicatorSourceContractEntries => Set<IndicatorSourceContractEntry>();
        public DbSet<MiniLisPackageReceipt> MiniLisPackageReceipts => Set<MiniLisPackageReceipt>();
        public DbSet<ManualIndicatorEntry> ManualIndicatorEntries => Set<ManualIndicatorEntry>();
        public DbSet<Complaint> Complaints => Set<Complaint>();
        public DbSet<ComplaintAction> ComplaintActions => Set<ComplaintAction>();

        // ── Improvement ──
        public DbSet<ProcessMapRecord> ProcessMaps => Set<ProcessMapRecord>();
        public DbSet<ProcessMapReview> ProcessMapReviews => Set<ProcessMapReview>();
        public DbSet<PortfolioRecord> PortfolioRecords => Set<PortfolioRecord>();
        public DbSet<Risk> Risks => Set<Risk>();
        public DbSet<AuditPlan> AuditPlans => Set<AuditPlan>();
        public DbSet<AuditFinding> AuditFindings => Set<AuditFinding>();
        public DbSet<ManagementReview> ManagementReviews => Set<ManagementReview>();
        public DbSet<QualityIndicator> QualityIndicators => Set<QualityIndicator>();
        public DbSet<IQCResult> IQCResults => Set<IQCResult>();
        public DbSet<IqcScheduledSession> IqcScheduledSessions => Set<IqcScheduledSession>();
        public DbSet<IqcSessionFact> IqcSessionFacts => Set<IqcSessionFact>();
        public DbSet<IqcSessionRevision> IqcSessionRevisions => Set<IqcSessionRevision>();
        public DbSet<ContingencyPlan> ContingencyPlans => Set<ContingencyPlan>();
        public DbSet<ContingencyIncident> ContingencyIncidents => Set<ContingencyIncident>();
        public DbSet<ContingencyAffectedStudy> ContingencyAffectedStudies => Set<ContingencyAffectedStudy>();
        public DbSet<ContingencyManualProcessing> ContingencyManualProcessings => Set<ContingencyManualProcessing>();
        public DbSet<ImpartialityDeclaration> ImpartialityDeclarations => Set<ImpartialityDeclaration>();
        public DbSet<ImpartialityCase> ImpartialityCases => Set<ImpartialityCase>();
        public DbSet<ImpartialityCaseReview> ImpartialityCaseReviews => Set<ImpartialityCaseReview>();
        public DbSet<SecondaryUseCase> SecondaryUseCases => Set<SecondaryUseCase>();
        public DbSet<SecondaryUseBatch> SecondaryUseBatches => Set<SecondaryUseBatch>();
        public DbSet<SecondaryUseEvent> SecondaryUseEvents => Set<SecondaryUseEvent>();
        public DbSet<EnvironmentalReading> EnvironmentalReadings => Set<EnvironmentalReading>();

        // ── EQA ──
        public DbSet<EQAProgram> EQAPrograms => Set<EQAProgram>();
        public DbSet<EQAEnrollment> EQAEnrollments => Set<EQAEnrollment>();
        public DbSet<EQAMapping> EQAMappings => Set<EQAMapping>();
        public DbSet<EQARound> EQARounds => Set<EQARound>();
        public DbSet<EQASample> EQASamples => Set<EQASample>();
        public DbSet<EQADeviation> EQADeviations => Set<EQADeviation>();
        public DbSet<EqaCoverageRecord> EqaCoverageRecords => Set<EqaCoverageRecord>();
        public DbSet<EqaCoverageEntry> EqaCoverageEntries => Set<EqaCoverageEntry>();
        public DbSet<EqaRoundReviewRecord> EqaRoundReviewRecords => Set<EqaRoundReviewRecord>();
        public DbSet<EqaRoundReviewEntry> EqaRoundReviewEntries => Set<EqaRoundReviewEntry>();

        // ── Methods ──
        public DbSet<Method> Methods => Set<Method>();
        public DbSet<MethodAuthorization> MethodAuthorizations => Set<MethodAuthorization>();
        public DbSet<MethodReagent> MethodReagents => Set<MethodReagent>();
        public DbSet<MeasurementUncertainty> MeasurementUncertainties => Set<MeasurementUncertainty>();
        public DbSet<MethodVersion> MethodVersions => Set<MethodVersion>();
        public DbSet<MethodValidation> MethodValidations => Set<MethodValidation>();

        // ── Audit & Config ──
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
        public DbSet<AuditChainLink> AuditChainLinks => Set<AuditChainLink>();
        public DbSet<DocumentReadingAssignment> DocumentReadingAssignments => Set<DocumentReadingAssignment>();
        public DbSet<DocumentReadingAction> DocumentReadingActions => Set<DocumentReadingAction>();
        public DbSet<DocumentPublication> DocumentPublications => Set<DocumentPublication>();
        public DbSet<DocumentPublicationAction> DocumentPublicationActions => Set<DocumentPublicationAction>();
        public DbSet<ExternalDocumentCatalog> ExternalDocumentCatalogs => Set<ExternalDocumentCatalog>();
        public DbSet<ExternalDocumentEdition> ExternalDocumentEditions => Set<ExternalDocumentEdition>();
        public DbSet<ExternalDocumentReview> ExternalDocumentReviews => Set<ExternalDocumentReview>();
        public DbSet<RetentionRule> RetentionRules => Set<RetentionRule>();
        public DbSet<RetentionCase> RetentionCases => Set<RetentionCase>();
        public DbSet<RetentionHold> RetentionHolds => Set<RetentionHold>();
        public DbSet<RetentionAction> RetentionActions => Set<RetentionAction>();
        public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
        public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<CocktailRecipe>(e =>
            {
                e.HasKey(r => r.Id);
                e.Property(r => r.Code).HasMaxLength(60);
                e.HasIndex(r => new { r.Code, r.Version }).IsUnique();
                e.Property(r => r.RevisionToken).IsConcurrencyToken();
            });
            modelBuilder.Entity<CocktailBatch>(e =>
            {
                e.HasKey(r => r.Id);
                e.HasIndex(r => r.LotNumber).IsUnique();
                e.Property(r => r.LotNumber).HasMaxLength(48);
                e.Property(r => r.RevisionToken).IsConcurrencyToken();
                e.HasOne<CocktailRecipe>().WithMany().HasForeignKey(r => r.RecipeId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<CocktailBatchComponent>(e =>
            {
                e.HasKey(r => r.Id);
                e.HasIndex(r => new { r.BatchId, r.ReagentId }).IsUnique();
                e.HasOne<CocktailBatch>().WithMany(r => r.Components).HasForeignKey(r => r.BatchId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<ReagentLot>().WithMany().HasForeignKey(r => r.ReagentLotId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<CocktailBatchEvent>(e =>
            {
                e.HasKey(r => r.Id);
                e.HasIndex(r => new { r.BatchId, r.Sequence }).IsUnique();
                e.HasOne<CocktailBatch>().WithMany(r => r.Events).HasForeignKey(r => r.BatchId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<DocumentReviewRecord>(e => {
                e.ToTable("DocumentReviewRecords"); e.HasKey(r => r.Id); e.Property(r => r.RevisionToken).IsConcurrencyToken();
                e.HasIndex(r => r.RecordNumber).IsUnique(); e.Property(r => r.RecordNumber).HasMaxLength(40);
                e.HasIndex(r => new { r.DocumentVersionId, r.OpenSlot }).IsUnique(); e.Property(r => r.OpenSlot).HasMaxLength(10);
                e.HasOne(r => r.Document).WithMany().HasForeignKey(r => r.DocumentId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(r => r.DocumentVersion).WithMany().HasForeignKey(r => r.DocumentVersionId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<DocumentReviewAction>(e => {
                e.ToTable("DocumentReviewActions"); e.HasKey(r => r.Id);
                e.HasOne(r => r.Record).WithMany(r => r.Actions).HasForeignKey(r => r.RecordId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<ControlledCopy>(e =>
            {
                e.ToTable("ControlledCopies"); e.HasKey(c => c.Id);
                e.HasIndex(c => c.CopyNumber).IsUnique(); e.Property(c => c.CopyNumber).HasMaxLength(40);
                e.Property(c => c.RevisionToken).IsConcurrencyToken();
                e.HasOne(c => c.Document).WithMany().HasForeignKey(c => c.DocumentId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(c => c.DocumentVersion).WithMany().HasForeignKey(c => c.DocumentVersionId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ControlledCopyReview>(e =>
            {
                e.ToTable("ControlledCopyReviews"); e.HasKey(c => c.Id);
                e.HasOne(c => c.Copy).WithMany(c => c.Reviews).HasForeignKey(c => c.CopyId).OnDelete(DeleteBehavior.Restrict);
            });

            // Map Identity Tables to clean names
            modelBuilder.Entity<ApplicationUser>(e =>
            {
                e.ToTable("Users");
                e.Property(u => u.FullName).HasMaxLength(200).IsRequired();
            });

            modelBuilder.Entity<ApplicationRole>(e =>
            {
                e.ToTable("Roles");
            });

            modelBuilder.Entity<IdentityUserRole<Guid>>(e => e.ToTable("UserRoles"));
            modelBuilder.Entity<IdentityUserClaim<Guid>>(e => e.ToTable("UserClaims"));
            modelBuilder.Entity<IdentityRoleClaim<Guid>>(e => e.ToTable("RoleClaims"));
            modelBuilder.Entity<IdentityUserLogin<Guid>>(e => e.ToTable("UserLogins"));
            modelBuilder.Entity<IdentityUserToken<Guid>>(e => e.ToTable("UserTokens"));

            modelBuilder.Entity<RolePermission>(e =>
            {
                e.ToTable("RolePermissions");
                e.HasKey(rp => rp.Id);
                e.HasIndex(rp => new { rp.RoleId, rp.Section }).IsUnique();
                e.Property(rp => rp.Section).HasMaxLength(100).IsRequired();
            });

            // ── Documents ──
            modelBuilder.Entity<PortfolioRecord>(e =>
            {
                e.ToTable("PortfolioRecords"); e.HasKey(r => r.Id);
                e.HasIndex(r => new { r.RecordNumber, r.EvaluationVersion }).IsUnique();
                e.Property(r => r.RecordNumber).HasMaxLength(80).IsRequired();
                e.Property(r => r.Title).HasMaxLength(200).IsRequired();
                e.Property(r => r.TemplateVersion).HasMaxLength(20).IsRequired();
                e.Property(r => r.RevisionToken).IsConcurrencyToken();
                e.Property(r => r.CreatedByName).HasMaxLength(200).IsRequired();
                e.Property(r => r.ApprovedByName).HasMaxLength(200);
                e.Property(r => r.ClosedByName).HasMaxLength(200);
                e.Property(r => r.AnnulledByName).HasMaxLength(200);
                e.HasOne(r => r.PreviousRecord).WithMany().HasForeignKey(r => r.PreviousRecordId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ProcessMapRecord>(e =>
            {
                e.ToTable("ProcessMaps"); e.HasKey(p => p.Id);
                e.HasIndex(p => new { p.MapNumber, p.Version }).IsUnique();
                e.Property(p => p.MapNumber).HasMaxLength(80).IsRequired();
                e.Property(p => p.Title).HasMaxLength(200).IsRequired();
                e.Property(p => p.Scope).HasMaxLength(4000).IsRequired();
                e.Property(p => p.TemplateVersion).HasMaxLength(20).IsRequired();
                e.Property(p => p.RevisionToken).IsConcurrencyToken();
                e.Property(p => p.CreatedByName).HasMaxLength(200).IsRequired();
                e.Property(p => p.ApprovedByName).HasMaxLength(200);
                e.Property(p => p.EndedByName).HasMaxLength(200);
                e.HasOne(p => p.PreviousMap).WithMany().HasForeignKey(p => p.PreviousMapId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(p => p.GraphDocumentVersion).WithMany().HasForeignKey(p => p.GraphDocumentVersionId).OnDelete(DeleteBehavior.Restrict);
                e.HasMany(p => p.Reviews).WithOne(r => r.ProcessMapRecord).HasForeignKey(r => r.ProcessMapRecordId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ProcessMapReview>(e =>
            {
                e.ToTable("ProcessMapReviews"); e.HasKey(r => r.Id);
                e.HasIndex(r => r.ReviewNumber).IsUnique();
                e.Property(r => r.ReviewNumber).HasMaxLength(80).IsRequired();
                e.Property(r => r.RevisionToken).IsConcurrencyToken();
                e.Property(r => r.Participants).HasMaxLength(2000).IsRequired();
                e.Property(r => r.Conclusions).HasMaxLength(8000).IsRequired();
                e.Property(r => r.ConfirmedByName).HasMaxLength(200).IsRequired();
                e.Property(r => r.ActionOwnerName).HasMaxLength(200);
                e.Property(r => r.ActionsCompletedByName).HasMaxLength(200);
                e.Property(r => r.AnnulledByName).HasMaxLength(200);
                e.HasOne(r => r.ActionOwnerStaff).WithMany().HasForeignKey(r => r.ActionOwnerStaffId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(r => r.EvidenceDocumentVersion).WithMany().HasForeignKey(r => r.EvidenceDocumentVersionId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Document>(e =>
            {
                e.ToTable("Documents");
                e.HasKey(d => d.Id);
                e.HasIndex(d => d.DocCode).IsUnique();
                e.Property(d => d.DocCode).HasMaxLength(50).IsRequired();
                e.Property(d => d.Title).HasMaxLength(500).IsRequired();
                e.Property(d => d.Area).HasMaxLength(200);
                e.Property(d => d.Process).HasMaxLength(200);
                e.Property(d => d.Status).HasConversion<string>().HasMaxLength(30);
                e.Property(d => d.RowVersion).IsRowVersion();
                e.HasQueryFilter(d => !d.IsDeleted);

                e.HasOne(d => d.DocumentType).WithMany().HasForeignKey(d => d.DocumentTypeId).OnDelete(DeleteBehavior.SetNull);
                e.HasOne(d => d.Folder).WithMany(f => f.Documents).HasForeignKey(d => d.FolderId).OnDelete(DeleteBehavior.SetNull);
                e.HasMany(d => d.Versions).WithOne().HasForeignKey(v => v.DocumentId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<DocumentVersion>(e =>
            {
                e.ToTable("DocumentVersions");
                e.HasKey(v => v.Id);
                e.Property(v => v.VersionLabel).HasMaxLength(50);
                e.Property(v => v.ChangeSummary).HasMaxLength(2000);
                e.Property(v => v.MimeType).HasMaxLength(200);
                e.Property(v => v.FileName).HasMaxLength(500);
                e.Property(v => v.Sha256).HasMaxLength(64);
                e.Property(v => v.RowVersion).IsRowVersion();
                e.Property(v => v.LocalFilePath).HasColumnName("RelativePath").HasMaxLength(1000);
                e.Ignore(v => v.CloudFileId);
                e.Ignore(v => v.CloudEtag);
            });

            modelBuilder.Entity<DocumentType>(e =>
            {
                e.ToTable("DocumentTypes");
                e.HasKey(t => t.Id);
                e.HasIndex(t => t.TypeCode).IsUnique();
                e.Property(t => t.TypeCode).HasMaxLength(30).IsRequired();
                e.Property(t => t.Name).HasMaxLength(200).IsRequired();
            });

            modelBuilder.Entity<Folder>(e =>
            {
                e.ToTable("Folders");
                e.HasKey(f => f.Id);
                e.Property(f => f.Name).HasMaxLength(200).IsRequired();
                e.HasMany(f => f.SubFolders).WithOne().HasForeignKey(f => f.ParentFolderId).OnDelete(DeleteBehavior.Restrict);
            });

            // ── Equipment ──
            modelBuilder.Entity<Equipment>(e =>
            {
                e.ToTable("Equipments");
                e.HasKey(eq => eq.Id);
                e.HasIndex(eq => eq.InternalId).IsUnique().HasFilter("[InternalId] IS NOT NULL");
                e.Property(eq => eq.Name).HasMaxLength(300).IsRequired();
                e.Property(eq => eq.Manufacturer).HasMaxLength(200);
                e.Property(eq => eq.Model).HasMaxLength(200);
                e.Property(eq => eq.SerialNumber).HasMaxLength(200);
                e.Property(eq => eq.InternalId).HasMaxLength(50);
                e.Property(eq => eq.AssetTag).HasMaxLength(50);
                e.Property(eq => eq.Location).HasMaxLength(300);
                e.Property(eq => eq.Status).HasConversion<int>();
                e.Property(eq => eq.RowVersion).IsRowVersion();
                e.HasQueryFilter(eq => !eq.IsDeleted);

                e.HasMany(eq => eq.MaintenancePlans).WithOne().HasForeignKey(p => p.EquipmentId);
                e.HasMany(eq => eq.MaintenanceEvents).WithOne().HasForeignKey(ev => ev.EquipmentId);
                e.HasMany(eq => eq.FunctionalQCs).WithOne(qc => qc.Equipment!).HasForeignKey(qc => qc.EquipmentId);
            });

            modelBuilder.Entity<MaintenancePlan>(e =>
            {
                e.ToTable("MaintenancePlans");
                e.HasKey(p => p.Id);
                e.Property(p => p.PlanName).HasMaxLength(300);
            });

            modelBuilder.Entity<MaintenanceEvent>(e =>
            {
                e.ToTable("MaintenanceEvents");
                e.HasKey(ev => ev.Id);
                e.Property(ev => ev.EventType).HasConversion<int>();
                e.Property(ev => ev.Outcome).HasMaxLength(100);
                e.Property(ev => ev.CertificatePath).HasMaxLength(1000);
                e.Property(ev => ev.Cost).HasColumnType("decimal(18,2)");
                e.Property(ev => ev.RowVersion).IsRowVersion();
            });

            modelBuilder.Entity<EquipmentHistory>(e =>
            {
                e.ToTable("EquipmentHistory");
                e.HasKey(h => h.Id);
                e.Property(h => h.ActionType).HasMaxLength(50);
                e.Property(h => h.UserName).HasMaxLength(200);
                e.HasIndex(h => h.EquipmentId);
            });

            modelBuilder.Entity<EquipmentFunctionalQC>(e =>
            {
                e.ToTable("EquipmentFunctionalQC");
                e.HasKey(qc => qc.Id);
                e.Property(qc => qc.LotNumber).HasMaxLength(100);
                e.HasIndex(qc => new { qc.EquipmentId, qc.PerformedAt });
                e.Property(qc => qc.Type).HasConversion<int>();
                e.Property(qc => qc.Outcome).HasConversion<int>();
                e.HasQueryFilter(qc => !qc.IsDeleted);
            });

            modelBuilder.Entity<EquipmentAcceptance>(e =>
            {
                e.ToTable("EquipmentAcceptances");
                e.HasKey(a => a.Id);
                e.HasOne(a => a.Equipment).WithOne().HasForeignKey<EquipmentAcceptance>(a => a.EquipmentId).OnDelete(DeleteBehavior.Cascade);
                e.Property(a => a.ReceptionCondition).HasMaxLength(50);
                e.Property(a => a.CriteriaMet).HasMaxLength(50);
                e.Property(a => a.AcceptanceOutcome).HasMaxLength(50);
            });

            modelBuilder.Entity<EquipmentCalibrationPlan>(e =>
            {
                e.ToTable("EquipmentCalibrationPlans");
                e.HasKey(p => p.Id);
                e.HasOne(p => p.Equipment).WithMany().HasForeignKey(p => p.EquipmentId).OnDelete(DeleteBehavior.Cascade);
                e.Property(p => p.ControlledMagnitude).HasMaxLength(150);
                e.Property(p => p.Tolerance).HasMaxLength(150);
                e.Property(p => p.ProviderOrMethod).HasMaxLength(300);
            });

            modelBuilder.Entity<EquipmentCalibrationRecord>(e =>
            {
                e.ToTable("EquipmentCalibrationRecords");
                e.HasKey(r => r.Id);
                e.HasOne(r => r.Equipment).WithMany().HasForeignKey(r => r.EquipmentId).OnDelete(DeleteBehavior.Cascade);
                e.Property(r => r.Outcome).HasConversion<int>();
                e.Property(r => r.Type).HasMaxLength(100);
                e.Property(r => r.Magnitude).HasMaxLength(150);
                e.Property(r => r.ObservedError).HasMaxLength(150);
                e.Property(r => r.MaxPermissibleError).HasMaxLength(150);
                e.Property(r => r.Uncertainty).HasMaxLength(150);
                e.Property(r => r.VolumeNominal).HasColumnType("decimal(18,4)");
                e.Property(r => r.VolumeTested).HasColumnType("decimal(18,4)");
                e.Property(r => r.SystematicError).HasColumnType("decimal(18,4)");
                e.Property(r => r.RandomError).HasColumnType("decimal(18,4)");
                e.Property(r => r.AcceptableLimit).HasColumnType("decimal(18,4)");
            });

            modelBuilder.Entity<EquipmentRepairRecord>(e =>
            {
                e.ToTable("EquipmentRepairRecords");
                e.HasKey(r => r.Id);
                e.HasOne(r => r.Equipment).WithMany().HasForeignKey(r => r.EquipmentId).OnDelete(DeleteBehavior.Cascade);
                e.Property(r => r.DetectedDuring).HasMaxLength(150);
                e.Property(r => r.Severity).HasMaxLength(50);
                e.Property(r => r.Outcome).HasMaxLength(50);
                e.Property(r => r.PerformedBy).HasMaxLength(300);
            });

            modelBuilder.Entity<EquipmentIncident>(e =>
            {
                e.ToTable("EquipmentIncidents");
                e.HasKey(i => i.Id);
                e.HasOne(i => i.Equipment).WithMany().HasForeignKey(i => i.EquipmentId).OnDelete(DeleteBehavior.Cascade);
                e.Property(i => i.IncidentType).HasMaxLength(150);
                e.Property(i => i.Severity).HasMaxLength(50);
                e.Property(i => i.IncidentStatus).HasMaxLength(50);
            });

            modelBuilder.Entity<EquipmentImpactAssessment>(e =>
            {
                e.ToTable("EquipmentImpactAssessments");
                e.HasKey(a => a.Id);
                e.HasOne(a => a.Equipment).WithMany().HasForeignKey(a => a.EquipmentId).OnDelete(DeleteBehavior.Cascade);
                e.Property(a => a.ImpactType).HasMaxLength(150);
                e.Property(a => a.Decision).HasMaxLength(150);
            });

            modelBuilder.Entity<EquipmentDecommission>(e =>
            {
                e.ToTable("EquipmentDecommissions");
                e.HasKey(d => d.Id);
                e.HasOne(d => d.Equipment).WithMany().HasForeignKey(d => d.EquipmentId).OnDelete(DeleteBehavior.Cascade);
                e.Property(d => d.Type).HasMaxLength(50);
                e.Property(d => d.Destination).HasMaxLength(150);
            });

            modelBuilder.Entity<EquipmentAlert>(e =>
            {
                e.ToTable("EquipmentAlerts");
                e.HasKey(a => a.Id);
                e.HasOne(a => a.Equipment).WithMany().HasForeignKey(a => a.EquipmentId).OnDelete(DeleteBehavior.Cascade);
                e.Property(a => a.Type).HasMaxLength(100);
                e.Property(a => a.Severity).HasMaxLength(30);
            });

            modelBuilder.Entity<EquipmentStatusHistory>(e =>
            {
                e.ToTable("EquipmentStatusHistories");
                e.HasKey(h => h.Id);
                e.HasOne(h => h.Equipment).WithMany().HasForeignKey(h => h.EquipmentId).OnDelete(DeleteBehavior.Cascade);
                e.Property(h => h.OldStatus).HasConversion<int>();
                e.Property(h => h.NewStatus).HasConversion<int>();
            });

            modelBuilder.Entity<EquipmentIndicatorSnapshot>(e =>
            {
                e.ToTable("EquipmentIndicatorSnapshots");
                e.HasKey(s => s.Id);
                e.Property(s => s.IndicatorKey).HasMaxLength(100);
            });

            // ── Inventory & Suppliers ──
            modelBuilder.Entity<Reagent>(e =>
            {
                e.ToTable("Reagents");
                e.HasKey(r => r.Id);
                e.Property(r => r.Name).HasMaxLength(300).IsRequired();
                e.Property(r => r.Manufacturer).HasMaxLength(200);
                e.Property(r => r.Reference).HasMaxLength(200);
                e.Property(r => r.ReagentType).HasMaxLength(100);
                e.Property(r => r.MinStock).HasColumnType("decimal(18,2)");
                e.Property(r => r.TargetStock).HasColumnType("decimal(18,2)");
                e.Property(r => r.ReorderQty).HasColumnType("decimal(18,2)");
                e.Property(r => r.RowVersion).IsRowVersion();
                e.HasQueryFilter(r => !r.IsDeleted);

                e.HasOne(r => r.Supplier).WithMany().HasForeignKey(r => r.SupplierId).OnDelete(DeleteBehavior.SetNull);
                e.HasOne(r => r.DefaultLocation).WithMany().HasForeignKey(r => r.DefaultLocationId).OnDelete(DeleteBehavior.SetNull);
                e.HasMany(r => r.Lots).WithOne().HasForeignKey(l => l.ReagentId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ReagentLot>(e =>
            {
                e.ToTable("ReagentLots");
                e.HasKey(l => l.Id);
                e.Property(l => l.LotNumber).HasMaxLength(100).IsRequired();
                e.Property(l => l.ReceivedQty).HasColumnType("decimal(18,2)");
                e.Property(l => l.AvailableQty).HasColumnType("decimal(18,2)");
                e.Property(l => l.Status).HasConversion<int>();
                e.Property(l => l.RowVersion).IsRowVersion();
                e.HasOne(l => l.Location).WithMany().HasForeignKey(l => l.LocationId).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<StorageLocation>(e =>
            {
                e.ToTable("StorageLocations");
                e.HasKey(l => l.Id);
                e.Property(l => l.Name).HasMaxLength(200).IsRequired();
            });

            modelBuilder.Entity<InventoryMovement>(e =>
            {
                e.ToTable("InventoryMovements");
                e.HasKey(m => m.Id);
                e.Property(m => m.Qty).HasColumnType("decimal(18,2)");
                e.Property(m => m.MovementType).HasConversion<int>();
                e.Property(m => m.Reason).HasMaxLength(500);
                e.HasOne(m => m.Reagent).WithMany().HasForeignKey(m => m.ReagentId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(m => m.ReagentLot).WithMany().HasForeignKey(m => m.ReagentLotId).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<ReagentType>(e =>
            {
                e.ToTable("ReagentTypes");
                e.HasKey(t => t.Id);
                e.Property(t => t.Name).HasMaxLength(200).IsRequired();
            });

            modelBuilder.Entity<Supplier>(e =>
            {
                e.ToTable("Suppliers");
                e.HasKey(s => s.Id);
                e.Property(s => s.Name).HasMaxLength(300).IsRequired();
                e.Property(s => s.Email).HasMaxLength(256);
                e.Property(s => s.Phone).HasMaxLength(50);
                e.Property(s => s.Type).HasConversion<int>();
                e.Property(s => s.QualityStatus).HasConversion<int>();
                e.Property(s => s.RowVersion).IsRowVersion();
                e.HasQueryFilter(s => !s.IsDeleted);
            });

            modelBuilder.Entity<SupplierEvaluation>(e =>
            {
                e.ToTable("SupplierEvaluations");
                e.HasKey(se => se.Id);
                e.Property(se => se.EvaluatedPeriod).HasMaxLength(50);
                e.Property(se => se.EvaluatorName).HasMaxLength(200);
                e.Property(se => se.Criticality).HasMaxLength(50);
                e.Property(se => se.Scope).HasMaxLength(500);
                e.Property(se => se.Decision).HasMaxLength(100);
                e.Property(se => se.AttachmentPath).HasMaxLength(1000);
                e.HasOne(se => se.Supplier).WithMany(s => s.Evaluations).HasForeignKey(se => se.SupplierId).OnDelete(DeleteBehavior.Cascade);
                e.Ignore(se => se.AverageScore);
            });

            // ── Staff & Training ──
            modelBuilder.Entity<OrganizationAssignment>(e =>
            {
                e.ToTable("OrganizationAssignments");
                e.HasKey(a => a.Id);
                e.HasIndex(a => new { a.RecordNumber, a.Version }).IsUnique();
                e.Property(a => a.RecordNumber).HasMaxLength(80).IsRequired();
                e.Property(a => a.TemplateVersion).HasMaxLength(20).IsRequired();
                e.Property(a => a.RevisionToken).IsConcurrencyToken();
                e.Property(a => a.FunctionName).HasMaxLength(200).IsRequired();
                e.Property(a => a.AuthorityScope).HasMaxLength(4000).IsRequired();
                e.Property(a => a.Duties).HasMaxLength(4000).IsRequired();
                e.Property(a => a.Limitations).HasMaxLength(4000);
                e.Property(a => a.AppointmentReference).HasMaxLength(500).IsRequired();
                e.Property(a => a.HolderName).HasMaxLength(200).IsRequired();
                e.Property(a => a.SubstituteName).HasMaxLength(200);
                e.Property(a => a.CreatedByName).HasMaxLength(200).IsRequired();
                e.Property(a => a.ApprovedByName).HasMaxLength(200);
                e.Property(a => a.EndedByName).HasMaxLength(200);
                e.HasOne(a => a.HolderStaff).WithMany().HasForeignKey(a => a.HolderStaffId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(a => a.SubstituteStaff).WithMany().HasForeignKey(a => a.SubstituteStaffId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(a => a.PreviousAssignment).WithMany().HasForeignKey(a => a.PreviousAssignmentId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(a => a.AppointmentEvidenceVersion).WithMany().HasForeignKey(a => a.AppointmentEvidenceVersionId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(a => a.HolderAcceptanceVersion).WithMany().HasForeignKey(a => a.HolderAcceptanceVersionId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(a => a.SubstituteAcceptanceVersion).WithMany().HasForeignKey(a => a.SubstituteAcceptanceVersionId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<OrganizationPeriodicReview>(e =>
            {
                e.HasKey(r=>r.Id);e.HasIndex(r=>new{r.AssignmentId,r.RecordedAt});
                e.HasOne(r=>r.Assignment).WithMany(r=>r.PeriodicReviews).HasForeignKey(r=>r.AssignmentId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<OrganizationPeriodicReview>().WithMany().HasForeignKey(r=>r.PreviousReviewId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<StaffProfile>(e =>
            {
                e.ToTable("StaffProfiles");
                e.HasKey(s => s.Id);
                e.Property(s => s.PositionTitle).HasMaxLength(200);
                e.Property(s => s.Department).HasMaxLength(200);
                e.Property(s => s.RowVersion).IsRowVersion();

                e.HasOne(s => s.User).WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.SetNull);
                e.HasMany(s => s.Trainings).WithOne(t => t.Staff!).HasForeignKey(t => t.StaffId);
                e.HasMany(s => s.CompetencyEvaluations).WithOne(c => c.Staff!).HasForeignKey(c => c.StaffId);
                e.HasMany(s => s.CompetencyStatuses).WithOne(cs => cs.Staff!).HasForeignKey(cs => cs.StaffId);
                e.HasMany(s => s.Authorizations).WithOne(a => a.Staff!).HasForeignKey(a => a.StaffId);
            });

            modelBuilder.Entity<TrainingTypeCatalog>(e =>
            {
                e.ToTable("TrainingTypeCatalogs");
                e.HasKey(t => t.Id);
                e.Property(t => t.Code).HasMaxLength(50);
                e.Property(t => t.Name).HasMaxLength(200);
            });

            modelBuilder.Entity<TrainingActivity>(e =>
            {
                e.ToTable("TrainingActivities");
                e.HasKey(a => a.Id);
                e.Property(a => a.Title).HasMaxLength(500);
                e.Property(a => a.Provider).HasMaxLength(300);
                e.Property(a => a.Modality).HasMaxLength(50);
                e.Property(a => a.Hours).HasColumnType("decimal(8,2)");
                e.Property(a => a.Status).HasMaxLength(30);

                e.HasOne(a => a.TrainingType).WithMany().HasForeignKey(a => a.TrainingTypeId).OnDelete(DeleteBehavior.Restrict);
                e.HasMany(a => a.Assignments).WithOne(s => s.TrainingActivity!).HasForeignKey(s => s.TrainingActivityId);
            });

            modelBuilder.Entity<StaffTraining>(e =>
            {
                e.ToTable("StaffTrainings");
                e.HasKey(st => st.Id);
                e.Property(st => st.ParticipationRole).HasMaxLength(50);
                e.Property(st => st.Result).HasMaxLength(50);
                e.Property(st => st.Status).HasMaxLength(30);
            });

            // ── Competency ──
            modelBuilder.Entity<CompetencyCatalog>(e =>
            {
                e.ToTable("CompetencyCatalogs");
                e.HasKey(c => c.Id);
                e.HasIndex(c => c.Code).IsUnique();
                e.Property(c => c.Code).HasMaxLength(50);
                e.Property(c => c.Name).HasMaxLength(300);
                e.Property(c => c.RoleScope).HasMaxLength(50);
                e.Property(c => c.Area).HasMaxLength(100);
            });

            modelBuilder.Entity<CompetencyEvalTemplate>(e =>
            {
                e.ToTable("CompetencyEvalTemplates");
                e.HasKey(t => t.Id);
                e.Property(t => t.Title).HasMaxLength(300);
                e.HasOne(t => t.Competency).WithMany().HasForeignKey(t => t.CompetencyId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<CompetencyAssessmentMethod>(e =>
            {
                e.ToTable("CompetencyAssessmentMethods");
                e.HasKey(m => m.Id);
                e.HasIndex(m => m.Code).IsUnique();
                e.Property(m => m.Code).HasMaxLength(50);
                e.Property(m => m.Name).HasMaxLength(200);
            });

            modelBuilder.Entity<CompetencyEvaluation>(e =>
            {
                e.ToTable("CompetencyEvaluations");
                e.HasKey(ev => ev.Id);
                e.Property(ev => ev.Outcome).HasMaxLength(50);
                e.Property(ev => ev.Status).HasMaxLength(30);

                e.HasOne(ev => ev.Competency).WithMany().HasForeignKey(ev => ev.CompetencyId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(ev => ev.Template).WithMany().HasForeignKey(ev => ev.TemplateId).OnDelete(DeleteBehavior.SetNull);
                e.HasMany(ev => ev.MethodsUsed).WithMany();
            });

            modelBuilder.Entity<StaffCompetencyStatus>(e =>
            {
                e.ToTable("StaffCompetencyStatuses");
                e.HasKey(cs => new { cs.StaffId, cs.CompetencyId });
                e.Property(cs => cs.CurrentStatus).HasMaxLength(50);
                e.HasOne(cs => cs.Competency).WithMany().HasForeignKey(cs => cs.CompetencyId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(cs => cs.LastEvaluation).WithMany().HasForeignKey(cs => cs.LastEvaluationId).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<Competency>(e =>
            {
                e.ToTable("Competencies");
                e.HasKey(c => c.Id);
                e.HasIndex(c => c.Code).IsUnique();
                e.Property(c => c.Code).HasMaxLength(50);
                e.Property(c => c.Name).HasMaxLength(300);
            });

            // ── Authorizations ──
            modelBuilder.Entity<AuthorizationCatalog>(e =>
            {
                e.ToTable("AuthorizationCatalogs");
                e.HasKey(a => a.Id);
                e.HasIndex(a => a.Code).IsUnique();
                e.Property(a => a.Code).HasMaxLength(50);
                e.Property(a => a.Name).HasMaxLength(300);
                e.Property(a => a.RoleScope).HasMaxLength(50);
                e.HasMany(a => a.RequiredCompetencies).WithOne(rc => rc.Authorization!).HasForeignKey(rc => rc.AuthorizationId);
            });

            modelBuilder.Entity<AuthorizationRequiredCompetency>(e =>
            {
                e.ToTable("AuthorizationRequiredCompetencies");
                e.HasKey(rc => new { rc.AuthorizationId, rc.CompetencyId });
                e.HasOne(rc => rc.Competency).WithMany().HasForeignKey(rc => rc.CompetencyId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<StaffAuthorization>(e =>
            {
                e.ToTable("StaffAuthorizations");
                e.HasKey(sa => sa.Id);
                e.Property(sa => sa.Status).HasMaxLength(30);
                e.Property(sa => sa.RowVersion).IsRowVersion();
                e.HasOne(sa => sa.Authorization).WithMany().HasForeignKey(sa => sa.AuthorizationId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(sa => sa.GrantedByUser).WithMany().HasForeignKey(sa => sa.GrantedByUserId).OnDelete(DeleteBehavior.Restrict);
            });

            // ── Quality (NC, CAPA, Complaints) ──
            modelBuilder.Entity<Nonconformity>(e =>
            {
                e.ToTable("Nonconformities");
                e.HasKey(nc => nc.Id);
                e.Property(nc => nc.Title).HasMaxLength(500).IsRequired();
                e.Property(nc => nc.Severity).HasConversion<int>();
                e.Property(nc => nc.Status).HasConversion<int>();
                e.Property(nc => nc.Origin).HasMaxLength(100);
                e.Property(nc => nc.RowVersion).IsRowVersion();
                e.HasMany(nc => nc.Actions).WithOne(a => a.Nonconformity!).HasForeignKey(a => a.NCId).OnDelete(DeleteBehavior.Cascade);
                e.HasQueryFilter(nc => !nc.IsDeleted);
            });

            modelBuilder.Entity<CapaAction>(e =>
            {
                e.ToTable("CapaActions");
                e.HasKey(a => a.Id);
                e.Property(a => a.ActionType).HasConversion<int>();
                e.Property(a => a.Status).HasConversion<int>();
                e.HasQueryFilter(a => !a.IsDeleted);
            });

            modelBuilder.Entity<Complaint>(e =>
            {
                e.ToTable("Complaints");
                e.HasKey(c => c.Id);
                e.Property(c => c.Source).HasMaxLength(300);
                e.Property(c => c.Category).HasConversion<int>();
                e.Property(c => c.ClaimantType).HasConversion<int>();
                e.Property(c => c.ClinicalImpact).HasConversion<int>();
                e.Property(c => c.Status).HasConversion<int>();
                e.Property(c => c.RowVersion).IsRowVersion();
                e.HasMany(c => c.Actions).WithOne().HasForeignKey(a => a.ComplaintId).OnDelete(DeleteBehavior.Cascade);
                e.HasQueryFilter(c => !c.IsDeleted);
            });

            modelBuilder.Entity<ComplaintAction>(e =>
            {
                e.ToTable("ComplaintActions");
                e.HasKey(a => a.Id);
                e.Property(a => a.ActionType).HasConversion<int>();
                e.Property(a => a.Status).HasConversion<int>();
            });

            // ── Improvement ──
            modelBuilder.Entity<AmfeRecord>(e =>
            {
                e.ToTable("AmfeRecords"); e.HasKey(r => r.Id);
                e.HasIndex(r => r.Code).IsUnique(); e.Property(r => r.Code).HasMaxLength(80);
                e.Property(r => r.RevisionToken).IsConcurrencyToken();
                e.HasMany(r => r.Revisions).WithOne().HasForeignKey(r => r.RecordId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<AmfeRevision>(e =>
            {
                e.ToTable("AmfeRevisions"); e.HasKey(r => r.Id);
                e.HasIndex(r => new { r.RecordId, r.Sequence }).IsUnique();
                e.Property(r => r.Action).HasMaxLength(80);
                e.Property(r => r.RecordedByName).HasMaxLength(200);
            });
            modelBuilder.Entity<Risk>(e =>
            {
                e.ToTable("Risks");
                e.HasKey(r => r.Id);
                e.Property(r => r.Title).HasMaxLength(500);
                e.Property(r => r.Category).HasMaxLength(100);
                e.Property(r => r.Likelihood).HasConversion<int>();
                e.Property(r => r.Impact).HasConversion<int>();
                e.Property(r => r.ResidualLikelihood).HasConversion<int?>();
                e.Property(r => r.ResidualImpact).HasConversion<int?>();
                e.Property(r => r.Status).HasConversion<int>();
                e.Property(r => r.RowVersion).IsRowVersion();
                e.Ignore(r => r.RiskScore);
                e.Ignore(r => r.ResidualRiskScore);
                e.HasOne(r => r.Owner).WithMany().HasForeignKey(r => r.OwnerUserId).OnDelete(DeleteBehavior.SetNull);
                e.HasOne(r => r.EvidenceDocument).WithMany().HasForeignKey(r => r.EvidenceDocumentId).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<SecondaryUseCase>(e =>
            {
                e.ToTable("SecondaryUseCases"); e.HasKey(c => c.Id);
                e.HasIndex(c => new { c.CaseNumber, c.Version }).IsUnique();
                e.HasIndex(c => new { c.RequesterUserId, c.Status });
                e.Property(c => c.RevisionToken).IsConcurrencyToken();
                e.Property(c => c.CaseNumber).HasMaxLength(80).IsRequired();
                e.Property(c => c.Title).HasMaxLength(200).IsRequired();
                e.Property(c => c.TemplateVersion).HasMaxLength(20).IsRequired();
                e.HasOne(c => c.PreviousCase).WithMany().HasForeignKey(c => c.PreviousCaseId).OnDelete(DeleteBehavior.Restrict);
                e.HasMany(c => c.Batches).WithOne(b => b.Case).HasForeignKey(b => b.CaseId).OnDelete(DeleteBehavior.Restrict);
                e.HasMany(c => c.Events).WithOne(e => e.Case).HasForeignKey(e => e.CaseId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<SecondaryUseBatch>(e =>
            {
                e.ToTable("SecondaryUseBatches"); e.HasKey(b => b.Id);
                e.HasIndex(b => new { b.CaseId, b.Code }).IsUnique();
                e.Property(b => b.Code).HasMaxLength(100).IsRequired();
                e.Property(b => b.RevisionToken).IsConcurrencyToken();
            });
            modelBuilder.Entity<SecondaryUseEvent>(e =>
            {
                e.ToTable("SecondaryUseEvents"); e.HasKey(e => e.Id);
                e.Property(e => e.RevisionToken).IsConcurrencyToken();
                e.HasOne(e => e.Batch).WithMany().HasForeignKey(e => e.BatchId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ImpartialityCase>(e =>
            {
                e.ToTable("ImpartialityCases"); e.HasKey(c => c.Id);
                e.HasIndex(c => c.CaseNumber).IsUnique();
                e.HasIndex(c => new { c.DeclarantUserId, c.Status });
                e.Property(c => c.CaseNumber).HasMaxLength(80).IsRequired();
                e.Property(c => c.TemplateVersion).HasMaxLength(20).IsRequired();
                e.Property(c => c.DeclarantName).HasMaxLength(200).IsRequired();
                e.Property(c => c.CreatedByName).HasMaxLength(200).IsRequired();
                e.Property(c => c.RevisionToken).IsConcurrencyToken();
                e.HasMany(c => c.Reviews).WithOne(r => r.Case).HasForeignKey(r => r.CaseId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ImpartialityCaseReview>(e =>
            {
                e.ToTable("ImpartialityCaseReviews"); e.HasKey(r => r.Id);
                e.HasIndex(r => new { r.CaseId, r.Number }).IsUnique();
                e.Property(r => r.RevisionToken).IsConcurrencyToken();
                e.Property(r => r.AssessedByName).HasMaxLength(200).IsRequired();
                e.Property(r => r.OwnerName).HasMaxLength(200).IsRequired();
            });
            modelBuilder.Entity<ImpartialityDeclaration>(e =>
            {
                e.ToTable("ImpartialityDeclarations");
                e.HasKey(d => d.Id);
                e.Property(d => d.DeclarantName).HasMaxLength(200).IsRequired();
                e.Property(d => d.Scope).HasMaxLength(300).IsRequired();
                e.Property(d => d.Status).HasConversion<int>();
                e.HasIndex(d => new { d.Status, d.NextReviewDate });
                e.HasOne(d => d.EvidenceDocument).WithMany().HasForeignKey(d => d.EvidenceDocumentId).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<EnvironmentalReading>(e =>
            {
                e.ToTable("EnvironmentalReadings");
                e.HasKey(r => r.Id);
                e.Property(r => r.Source).HasConversion<int>();
                e.Property(r => r.TemperatureCelsius).HasPrecision(8, 2);
                e.Property(r => r.HumidityPercent).HasPrecision(8, 2);
                e.Property(r => r.ImportedByName).HasMaxLength(200);
                e.Property(r => r.ImportBatchId).HasMaxLength(64);
                e.HasIndex(r => new { r.RecordedAt, r.Source });
                e.HasIndex(r => r.ImportBatchId);
            });

            modelBuilder.Entity<AuditPlan>(e =>
            {
                e.ToTable("AuditPlans");
                e.HasKey(a => a.Id);
                e.Property(a => a.Title).HasMaxLength(500);
                e.Property(a => a.Status).HasConversion<int>();
                e.Property(a => a.InternalAuditors).HasMaxLength(500);
                e.Property(a => a.ApprovedByName).HasMaxLength(200);
                e.Property(a => a.RowVersion).IsRowVersion();
                e.HasOne(a => a.ReportDocument).WithMany().HasForeignKey(a => a.ReportDocumentId).OnDelete(DeleteBehavior.SetNull);
                e.HasMany(a => a.Findings).WithOne().HasForeignKey(f => f.AuditPlanId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<AuditFinding>(e =>
            {
                e.ToTable("AuditFindings");
                e.HasKey(f => f.Id);
                e.Property(f => f.Type).HasConversion<int>();
                e.Property(f => f.IsoRequirement).HasMaxLength(100);
                e.HasOne(f => f.RelatedNC).WithMany().HasForeignKey(f => f.RelatedNCId).OnDelete(DeleteBehavior.SetNull);
                e.HasOne(f => f.EvidenceDocument).WithMany().HasForeignKey(f => f.EvidenceDocumentId).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<ManagementReview>(e =>
            {
                e.ToTable("ManagementReviews");
                e.HasKey(r => r.Id);
                e.Property(r => r.ApprovedByName).HasMaxLength(200);
                e.HasOne(r => r.MinutesDocument).WithMany().HasForeignKey(r => r.MinutesDocumentId).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<QualityIndicator>(e =>
            {
                e.ToTable("QualityIndicators");
                e.HasKey(i => i.Id);
                e.Property(i => i.Name).HasMaxLength(300);
                e.Property(i => i.Area).HasMaxLength(150);
                e.Property(i => i.Period).HasMaxLength(50);
                e.Property(i => i.Unit).HasMaxLength(50);
                e.Property(i => i.Trend).HasMaxLength(50);
                e.Property(i => i.TargetRule).HasMaxLength(20);
                e.Property(i => i.TargetValue).HasPrecision(18, 2);
                e.Property(i => i.ActualValue).HasPrecision(18, 2);
                e.Property(i => i.ApprovedByName).HasMaxLength(200);
                e.HasIndex(i => new { i.Name, i.Period });
                e.HasOne(i => i.EvidenceDocument).WithMany().HasForeignKey(i => i.EvidenceDocumentId).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<IQCResult>(e =>
            {
                e.ToTable("IQCResults");
                e.HasKey(r => r.Id);
                e.Property(r => r.EquipmentName).HasMaxLength(300);
                e.Property(r => r.AnalyteName).HasMaxLength(300);
                e.Property(r => r.Level).HasMaxLength(100);
                e.Property(r => r.Status).HasConversion<int>();
                e.Property(r => r.WestgardRule).HasMaxLength(30);
                e.HasIndex(r => new { r.EquipmentName, r.AnalyteName, r.Date });
            });

            modelBuilder.Entity<ContingencyPlan>(e =>
            {
                e.ToTable("ContingencyPlans");
                e.HasKey(p => p.Id);
                e.Property(p => p.Title).HasMaxLength(500);
                e.Property(p => p.Status).HasConversion<int>();
            });

            modelBuilder.Entity<ContingencyIncident>(e =>
            {
                e.ToTable("ContingencyIncidents");
                e.HasKey(i => i.Id);
                e.HasIndex(i => i.IncidentNumber).IsUnique();
                e.Property(i => i.RegisterCode).HasMaxLength(50).IsRequired();
                e.Property(i => i.IncidentNumber).HasMaxLength(80).IsRequired();
                e.Property(i => i.Level).HasMaxLength(50).IsRequired();
                e.Property(i => i.Cause).HasMaxLength(1000).IsRequired();
                e.Property(i => i.AffectedSystems).HasMaxLength(1000).IsRequired();
                e.Property(i => i.AffectedScope).HasMaxLength(2000).IsRequired();
                e.Property(i => i.ResponsiblePerson).HasMaxLength(200).IsRequired();
                e.Property(i => i.CreatedByName).HasMaxLength(200).IsRequired();
                e.Property(i => i.TemplateVersion).HasMaxLength(20).IsRequired();
                e.Property(i => i.RevisionToken).IsConcurrencyToken();
                e.Property(i => i.ClosedByName).HasMaxLength(200);
                e.Property(i => i.Status).HasConversion<int>();
                e.HasOne(i => i.EvidenceDocument).WithMany().HasForeignKey(i => i.EvidenceDocumentId).OnDelete(DeleteBehavior.SetNull);
                e.HasMany(i => i.AffectedStudies).WithOne(s => s.ContingencyIncident!).HasForeignKey(s => s.ContingencyIncidentId).OnDelete(DeleteBehavior.Cascade);
                e.HasMany(i => i.ManualProcessings).WithOne(p => p.ContingencyIncident!).HasForeignKey(p => p.ContingencyIncidentId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ContingencyAffectedStudy>(e =>
            {
                e.ToTable("ContingencyAffectedStudies");
                e.HasKey(s => s.Id);
                e.Property(s => s.ReferenceCode).HasMaxLength(150).IsRequired();
                e.Property(s => s.StudyOrProcess).HasMaxLength(500).IsRequired();
                e.Property(s => s.Priority).HasMaxLength(50).IsRequired();
                e.Property(s => s.Decision).HasMaxLength(1000).IsRequired();
                e.Property(s => s.RecordedByName).HasMaxLength(200).IsRequired();
            });

            modelBuilder.Entity<ContingencyManualProcessing>(e =>
            {
                e.ToTable("ContingencyManualProcessings");
                e.HasKey(p => p.Id);
                e.Property(p => p.RequestReference).HasMaxLength(150).IsRequired();
                e.Property(p => p.Activity).HasMaxLength(1000).IsRequired();
                e.Property(p => p.PerformedBy).HasMaxLength(200).IsRequired();
                e.Property(p => p.ReconciledByName).HasMaxLength(200);
            });

            // ── EQA ──
            modelBuilder.Entity<EQAProgram>(e =>
            {
                e.ToTable("EQAPrograms");
                e.HasKey(p => p.Id);
                e.HasIndex(p => p.InternalCode).IsUnique().HasFilter("IsDeleted = 0");
                e.Property(p => p.InternalCode).HasMaxLength(50);
                e.Property(p => p.Name).HasMaxLength(300);
                e.Property(p => p.Provider).HasMaxLength(300);
                e.Property(p => p.CoordinatorEntity).HasMaxLength(300);
                e.Property(p => p.Area).HasMaxLength(150);
                e.Property(p => p.SubArea).HasConversion<int>();
                e.Property(p => p.SampleType).HasConversion<int>();
                e.Property(p => p.Periodicity).HasMaxLength(100);
                e.Property(p => p.Status).HasConversion<int>();
                e.HasMany(p => p.Enrollments).WithOne().HasForeignKey(en => en.ProgramId).OnDelete(DeleteBehavior.Cascade);
                e.HasMany(p => p.TestMappings).WithOne().HasForeignKey(m => m.ProgramId).OnDelete(DeleteBehavior.Cascade);
                e.HasMany(p => p.Rounds).WithOne().HasForeignKey(r => r.ProgramId).OnDelete(DeleteBehavior.Cascade);
                e.HasQueryFilter(p => !p.IsDeleted);
            });

            modelBuilder.Entity<EQAEnrollment>(e =>
            {
                e.ToTable("EQAEnrollments");
                e.HasKey(en => en.Id);
                e.HasIndex(en => new { en.ProgramId, en.Year }).IsUnique().HasFilter("IsDeleted = 0");
                e.Property(en => en.Status).HasConversion<int>();
                e.Property(en => en.ParticipantCode).HasMaxLength(100);
                e.Property(en => en.ExternalPlatformUrl).HasMaxLength(500);
                e.Property(en => en.ExternalUser).HasMaxLength(150);
                e.Property(en => en.Cost).HasColumnType("decimal(18,2)");
                e.Property(en => en.EvidenceFileName).HasMaxLength(500);
                e.Property(en => en.EvidenceFilePath).HasMaxLength(1000);
                e.HasQueryFilter(en => !en.IsDeleted);
            });

            modelBuilder.Entity<EQAMapping>(e =>
            {
                e.ToTable("EQAMappings");
                e.HasKey(m => m.Id);
                e.HasIndex(m => new { m.ProgramId, m.InternalTestName }).IsUnique().HasFilter("IsDeleted = 0");
                e.Property(m => m.InternalTestName).HasMaxLength(200);
                e.Property(m => m.Panel).HasMaxLength(150);
                e.Property(m => m.ResultType).HasConversion<int>();
                e.Property(m => m.CoverageLevel).HasMaxLength(100);
                e.Property(m => m.Criticidad).HasMaxLength(50);
                e.HasQueryFilter(m => !m.IsDeleted);
            });

            modelBuilder.Entity<EQARound>(e =>
            {
                e.ToTable("EQARounds");
                e.HasKey(r => r.Id);
                e.HasIndex(r => new { r.ProgramId, r.Year, r.RoundNumber }).IsUnique().HasFilter("IsDeleted = 0");
                e.Property(r => r.ExternalCode).HasMaxLength(100);
                e.Property(r => r.Status).HasConversion<int>();
                e.Property(r => r.RoundType).HasConversion<int>();
                e.Property(r => r.ReportFileName).HasMaxLength(500);
                e.Property(r => r.ReportFilePath).HasMaxLength(1000);
                e.Property(r => r.CertificateFileName).HasMaxLength(500);
                e.Property(r => r.CertificateFilePath).HasMaxLength(1000);
                e.Property(r => r.GlobalOutcome).HasConversion<int>();
                e.Property(r => r.GlobalScore).HasColumnType("decimal(10,2)");
                e.HasMany(r => r.Samples).WithOne().HasForeignKey(s => s.RoundId).OnDelete(DeleteBehavior.Cascade);
                e.HasMany(r => r.Deviations).WithOne().HasForeignKey(d => d.RoundId).OnDelete(DeleteBehavior.Cascade);
                e.HasQueryFilter(r => !r.IsDeleted);
            });

            modelBuilder.Entity<EQASample>(e =>
            {
                e.ToTable("EQASamples");
                e.HasKey(s => s.Id);
                e.Property(s => s.InternalCode).HasMaxLength(100);
                e.Property(s => s.ExternalCode).HasMaxLength(100);
                e.Property(s => s.SampleType).HasMaxLength(150);
                e.Property(s => s.ReceiptStatus).HasConversion<int>();
                e.Property(s => s.Integrity).HasConversion<int>();
                e.Property(s => s.TempAtReceipt).HasColumnType("decimal(6,2)");
                e.Property(s => s.ReceivedVolume).HasColumnType("decimal(10,4)");
                e.Property(s => s.Anticoagulant).HasMaxLength(100);
                e.Property(s => s.FileName).HasMaxLength(500);
                e.Property(s => s.FileFormat).HasMaxLength(50);
                e.Property(s => s.IntegrityChecksum).HasMaxLength(100);
                e.Property(s => s.AnalysisSoftware).HasMaxLength(150);
                e.Property(s => s.SoftwareVersion).HasMaxLength(50);
                e.Property(s => s.ProcessingEvidencePath).HasMaxLength(1000);
                e.Property(s => s.SubmittedEvidencePath).HasMaxLength(1000);
            });

            modelBuilder.Entity<EQADeviation>(e =>
            {
                e.ToTable("EQADeviations");
                e.HasKey(d => d.Id);
                e.Property(d => d.DeviationType).HasMaxLength(150);
                e.Property(d => d.Severity).HasConversion<int>();
                e.Property(d => d.Status).HasMaxLength(50);
                e.Property(d => d.EvidenceFileName).HasMaxLength(500);
                e.Property(d => d.EvidenceFilePath).HasMaxLength(1000);
                e.Property(d => d.EffectivenessOutcome).HasMaxLength(50);
                e.Property(d => d.EffectivenessEvidencePath).HasMaxLength(1000);
                e.HasQueryFilter(d => !d.IsDeleted);
            });

            // ── Methods ──
            modelBuilder.Entity<Method>(e =>
            {
                e.ToTable("Methods");
                e.HasKey(m => m.Id);
                e.HasIndex(m => m.Code).IsUnique();
                e.Property(m => m.Code).HasMaxLength(50);
                e.Property(m => m.Name).HasMaxLength(300);
                e.Property(m => m.Status).HasConversion<int>();
                e.Property(m => m.RegulatoryClassification).HasConversion<int>();
                e.Property(m => m.ResultType).HasConversion<int>();
                e.Property(m => m.RowVersion).IsRowVersion();
                e.HasMany(m => m.Authorizations).WithOne().HasForeignKey(a => a.MethodId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<MethodVersion>(e =>
            {
                e.ToTable("MethodVersions");
                e.HasKey(v => v.Id);
                e.HasIndex(v => new { v.MethodId, v.Version }).IsUnique();
                e.Property(v => v.Manufacturer).HasMaxLength(300);
                e.Property(v => v.InstructionsForUseVersion).HasMaxLength(100);
            });

            modelBuilder.Entity<MethodValidation>(e =>
            {
                e.ToTable("MethodValidations");
                e.HasKey(v => v.Id);
                e.Property(v => v.Characteristic).HasConversion<int>();
                e.Property(v => v.AcceptanceCriteria).HasMaxLength(2000);
            });

            modelBuilder.Entity<MethodAuthorization>(e =>
            {
                e.ToTable("MethodAuthorizations");
                e.HasKey(a => a.Id);
                e.Property(a => a.UserName).HasMaxLength(200);
            });

            modelBuilder.Entity<MethodReagent>(e =>
            {
                e.ToTable("MethodReagents");
                e.HasKey(r => r.Id);
                e.Property(r => r.ReagentName).HasMaxLength(300);
            });

            modelBuilder.Entity<MeasurementUncertainty>(e =>
            {
                e.ToTable("MeasurementUncertainties");
                e.HasKey(m => m.Id);
                e.Property(m => m.AnalyteName).HasMaxLength(300);
                e.Property(m => m.Unit).HasMaxLength(50);
                e.Property(m => m.ConfidenceLevel).HasMaxLength(30);
                e.Property(m => m.MeasurementRange).HasMaxLength(500);
            });

            modelBuilder.Entity<DocumentReadingAssignment>(e =>
            {
                e.ToTable("DocumentReadingAssignments"); e.HasKey(r => r.Id); e.Property(r => r.RevisionToken).IsConcurrencyToken();
                e.HasIndex(r => r.RecordNumber).IsUnique(); e.HasIndex(r => new { r.DocumentVersionId, r.ReaderUserId, r.OpenSlot }).IsUnique();
                e.HasOne(r => r.Document).WithMany().HasForeignKey(r => r.DocumentId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(r => r.DocumentVersion).WithMany().HasForeignKey(r => r.DocumentVersionId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(r => r.StaffProfile).WithMany().HasForeignKey(r => r.StaffProfileId).OnDelete(DeleteBehavior.Restrict);
                e.Property(r => r.Instructions).HasMaxLength(4000); e.Property(r => r.SourceFingerprint).HasMaxLength(64);
                e.HasOne<DocumentPublication>().WithMany().HasForeignKey(r => r.PreparationPublicationId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<DocumentReadingAction>(e =>
            {
                e.ToTable("DocumentReadingActions"); e.HasKey(r => r.Id);
                e.HasOne(r => r.Assignment).WithMany(r => r.Actions).HasForeignKey(r => r.AssignmentId).OnDelete(DeleteBehavior.Restrict);
                e.Property(r => r.Notes).HasMaxLength(4000);
            });

            modelBuilder.Entity<DocumentPublication>(e =>
            {
                e.ToTable("DocumentPublications"); e.HasKey(r => r.Id); e.Property(r => r.RevisionToken).IsConcurrencyToken();
                e.HasIndex(r => new { r.DocumentId, r.OpenSlot }).IsUnique(); e.HasIndex(r => r.RecordNumber).IsUnique(); e.HasIndex(r => r.CandidateVersionId).IsUnique();
                e.HasOne<Document>().WithMany().HasForeignKey(r => r.DocumentId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<DocumentVersion>().WithMany().HasForeignKey(r => r.BaseVersionId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<DocumentVersion>().WithMany().HasForeignKey(r => r.CandidateVersionId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<DocumentPublicationAction>(e =>
            {
                e.ToTable("DocumentPublicationActions"); e.HasKey(r => r.Id);
                e.HasOne(r => r.Publication).WithMany(r => r.Actions).HasForeignKey(r => r.PublicationId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<ExternalDocumentCatalog>(e =>
            {
                e.HasKey(c => c.Id); e.HasIndex(c => c.CatalogCode).IsUnique(); e.HasIndex(c => c.IdentityKey).IsUnique(); e.Property(c => c.CatalogCode).HasMaxLength(100);
            });
            modelBuilder.Entity<ExternalDocumentEdition>(e =>
            {
                e.HasKey(c => c.Id); e.Property(c => c.RevisionToken).IsConcurrencyToken(); e.HasIndex(c => c.RecordNumber).IsUnique();
                e.HasIndex(c => new { c.CatalogId, c.EditionKey }).IsUnique(); e.HasIndex(c => new { c.CatalogId, c.Slot }).IsUnique();
                e.HasOne(c => c.Catalog).WithMany(c => c.Editions).HasForeignKey(c => c.CatalogId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ExternalDocumentReview>(e =>
            {
                e.HasKey(c => c.Id); e.Property(c => c.RevisionToken).IsConcurrencyToken(); e.HasIndex(c => c.RecordNumber).IsUnique();
                e.HasOne(c => c.Edition).WithMany(c => c.Reviews).HasForeignKey(c => c.EditionId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<RetentionRule>(e =>
            {
                e.HasKey(r=>r.Id);e.Property(r=>r.RevisionToken).IsConcurrencyToken();e.HasIndex(r=>new{r.Code,r.Version}).IsUnique();e.HasIndex(r=>new{r.Code,r.Slot}).IsUnique();
            });
            modelBuilder.Entity<RetentionCase>(e =>
            {
                e.HasKey(r=>r.Id);e.Property(r=>r.RevisionToken).IsConcurrencyToken();e.HasIndex(r=>r.RecordNumber).IsUnique();e.HasIndex(r=>new{r.SourceKey,r.Slot}).IsUnique();
                e.HasOne(r=>r.Rule).WithMany().HasForeignKey(r=>r.RuleId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<RetentionRule>().WithMany().HasForeignKey(r=>r.InitialRuleId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<DocumentVersion>().WithMany().HasForeignKey(r=>r.DocumentVersionId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<RetentionHold>(e =>{e.HasKey(r=>r.Id);e.HasOne(r=>r.Case).WithMany(r=>r.Holds).HasForeignKey(r=>r.CaseId).OnDelete(DeleteBehavior.Restrict);});
            modelBuilder.Entity<RetentionAction>(e =>
            {
                e.HasKey(r=>r.Id);e.HasOne(r=>r.Rule).WithMany(r=>r.Actions).HasForeignKey(r=>r.RuleId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(r=>r.Case).WithMany(r=>r.Actions).HasForeignKey(r=>r.CaseId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<SupplierQualificationScope>(e =>
            {
                e.HasKey(s=>s.Id); e.HasIndex(s=>new{s.SupplierId,s.Code}).IsUnique(); e.Property(s=>s.RevisionToken).IsConcurrencyToken();
                e.HasOne<Supplier>().WithMany().HasForeignKey(s=>s.SupplierId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<SupplierQualification>(e =>
            {
                e.HasKey(s=>s.Id);e.Property(s=>s.RevisionToken).IsConcurrencyToken();e.HasIndex(s=>new{s.ScopeId,s.Version}).IsUnique();e.HasIndex(s=>new{s.ScopeId,s.Slot}).IsUnique();
                e.HasOne(s=>s.Scope).WithMany(s=>s.Assessments).HasForeignKey(s=>s.ScopeId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<SupplierQualificationAction>(e =>
            {
                e.HasKey(s=>s.Id);e.HasOne(s=>s.Scope).WithMany(s=>s.Actions).HasForeignKey(s=>s.ScopeId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<SupplierQualification>().WithMany().HasForeignKey(s=>s.AssessmentId).OnDelete(DeleteBehavior.Restrict);
            });
            // ── Audit & System ──
            modelBuilder.Entity<AuditChainLink>(e =>
            {
                e.ToTable("AuditChainLinks"); e.HasKey(l => l.AuditLogId); e.HasIndex(l => l.Sequence).IsUnique();
                e.HasOne(l => l.AuditLog).WithOne().HasForeignKey<AuditChainLink>(l => l.AuditLogId).OnDelete(DeleteBehavior.Restrict);
                e.Property(l => l.EventHash).HasMaxLength(64); e.Property(l => l.EventDigest).HasMaxLength(64);
                e.Property(l => l.PreviousEventHash).HasMaxLength(64); e.Property(l => l.PreviousLinkHash).HasMaxLength(64); e.Property(l => l.LinkHash).HasMaxLength(64);
            });
            modelBuilder.Entity<AuditLog>(e =>
            {
                e.ToTable("AuditLogs");
                e.HasKey(a => a.Id);
                e.Property(a => a.Action).HasMaxLength(50).IsRequired();
                e.Property(a => a.EntityType).HasMaxLength(100).IsRequired();
                e.Property(a => a.UserName).HasMaxLength(200);
                e.Property(a => a.MachineName).HasMaxLength(100);
                e.Property(a => a.Result).HasMaxLength(30);
                e.Property(a => a.IntegrityHash).HasMaxLength(64);
                e.Property(a => a.IntegrityVersion).HasDefaultValue(1);
                e.HasIndex(a => a.Timestamp);
                e.HasIndex(a => a.EntityType);
            });

            modelBuilder.Entity<EqaCoverageRecord>(e =>
            {
                e.ToTable("EqaCoverageRecords"); e.HasKey(r => r.Id);
                e.HasIndex(r => r.MethodId).IsUnique();
                e.Property(r => r.RevisionToken).IsConcurrencyToken();
                e.HasOne<Method>().WithMany().HasForeignKey(r => r.MethodId).OnDelete(DeleteBehavior.Restrict);
                e.HasMany(r => r.Entries).WithOne().HasForeignKey(r => r.RecordId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ContinuityIndicatorCalculation>(e=>
            {
                e.ToTable("ContinuityIndicatorCalculations");e.HasKey(r=>r.Id);e.HasIndex(r=>new{r.From,r.To});
            });
            modelBuilder.Entity<ServiceAvailabilityCalculation>(e=>
            {
                e.ToTable("ServiceAvailabilityCalculations");e.HasKey(r=>r.Id);e.HasIndex(r=>new{r.From,r.To,r.CutoffUtc});
            });
            modelBuilder.Entity<CriticalCoverageCalculation>(e=>
            {
                e.ToTable("CriticalCoverageCalculations");e.HasKey(r=>r.Id);e.HasIndex(r=>r.CapturedUtc);
            });
            modelBuilder.Entity<CapaIndicatorCalculation>(e=>
            {
                e.ToTable("CapaIndicatorCalculations");e.HasKey(r=>r.Id);e.HasIndex(r=>new{r.From,r.To,r.IncludeArchived});
            });
            modelBuilder.Entity<IndicatorSourceContractEntry>(e =>
            {
                e.ToTable("IndicatorSourceContractEntries");
                e.HasKey(r => r.Id);
                e.Property(r => r.IndicatorCode).HasMaxLength(4);
                e.HasIndex(r => new { r.IndicatorCode, r.Sequence }).IsUnique();
                e.HasIndex(r => r.PreviousEntryId).IsUnique().HasFilter("PreviousEntryId IS NOT NULL");
                e.HasOne<IndicatorSourceContractEntry>().WithMany().HasForeignKey(r => r.PreviousEntryId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<IndicatorSourceContractEntry>().WithMany().HasForeignKey(r => r.TargetEntryId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<MiniLisPackageReceipt>(e =>
            {
                e.ToTable("MiniLisPackageReceipts");
                e.HasKey(r => r.Id);
                e.HasIndex(r => new { r.PackageFingerprint, r.ParserVersion }).IsUnique();
                e.HasIndex(r => new { r.From, r.To });
            });
            modelBuilder.Entity<ManualIndicatorEntry>(e =>
            {
                e.ToTable("ManualIndicatorEntries"); e.HasKey(r=>r.Id);
                e.HasIndex(r=>new{r.RecordId,r.Sequence}).IsUnique();
                e.HasIndex(r=>new{r.ScopeKey,r.Sequence}).IsUnique();
                e.Property(r=>r.ScopeKey).HasMaxLength(64); e.Property(r=>r.Code).HasMaxLength(4);
                e.HasIndex(r=>r.PreviousEntryId).IsUnique().HasFilter("PreviousEntryId IS NOT NULL");
                e.HasOne<ManualIndicatorEntry>().WithMany().HasForeignKey(r=>r.PreviousEntryId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ContinuityReconciliation>(e=>
            {
                e.ToTable("ContinuityReconciliations");e.HasKey(r=>r.Id);e.HasIndex(r=>new{r.From,r.To}).IsUnique();e.Property(r=>r.RevisionToken).IsConcurrencyToken();e.HasMany(r=>r.Entries).WithOne().HasForeignKey(r=>r.RecordId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ContinuityReconciliationEntry>(e=>
            {
                e.ToTable("ContinuityReconciliationEntries");e.HasKey(r=>r.Id);e.HasIndex(r=>new{r.RecordId,r.Sequence}).IsUnique();e.HasIndex(r=>r.PreviousEntryId).IsUnique().HasFilter("PreviousEntryId IS NOT NULL");e.HasOne<ContinuityReconciliationEntry>().WithMany().HasForeignKey(r=>r.PreviousEntryId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ContingencyRecoveryRecord>(e=>
            {
                e.ToTable("ContingencyRecoveryRecords");e.HasKey(r=>r.Id);e.HasIndex(r=>r.FollowupRecordId).IsUnique();e.Property(r=>r.RevisionToken).IsConcurrencyToken();e.HasOne<ContingencyFollowupRecord>().WithMany().HasForeignKey(r=>r.FollowupRecordId).OnDelete(DeleteBehavior.Restrict);e.HasMany(r=>r.Entries).WithOne().HasForeignKey(r=>r.RecordId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ContingencyRecoveryEntry>(e=>
            {
                e.ToTable("ContingencyRecoveryEntries");e.HasKey(r=>r.Id);e.HasIndex(r=>new{r.RecordId,r.Sequence}).IsUnique();e.HasIndex(r=>r.PreviousEntryId).IsUnique().HasFilter("PreviousEntryId IS NOT NULL");e.HasOne<ContingencyRecoveryEntry>().WithMany().HasForeignKey(r=>r.PreviousEntryId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ContingencyFollowupRecord>(e=>
            {
                e.ToTable("ContingencyFollowupRecords");e.HasKey(r=>r.Id);e.HasIndex(r=>r.IncidentId).IsUnique();e.Property(r=>r.RevisionToken).IsConcurrencyToken();e.HasOne<ContingencyIncident>().WithMany().HasForeignKey(r=>r.IncidentId).OnDelete(DeleteBehavior.Restrict);e.HasMany(r=>r.Entries).WithOne().HasForeignKey(r=>r.RecordId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ContingencyFollowupEntry>(e=>
            {
                e.ToTable("ContingencyFollowupEntries");e.HasKey(r=>r.Id);e.HasIndex(r=>new{r.RecordId,r.Sequence}).IsUnique();e.HasIndex(r=>r.PreviousEntryId).IsUnique().HasFilter("PreviousEntryId IS NOT NULL");e.HasOne<ContingencyFollowupEntry>().WithMany().HasForeignKey(r=>r.PreviousEntryId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ContinuityDrillEvaluation>(e=>
            {
                e.ToTable("ContinuityDrillEvaluations");e.HasKey(r=>r.Id);e.HasIndex(r=>r.PlanRecordId).IsUnique();e.Property(r=>r.RevisionToken).IsConcurrencyToken();e.HasOne<ContinuityDrillRecord>().WithMany().HasForeignKey(r=>r.PlanRecordId).OnDelete(DeleteBehavior.Restrict);e.HasMany(r=>r.Entries).WithOne().HasForeignKey(r=>r.RecordId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ContinuityDrillEvaluationEntry>(e=>
            {
                e.ToTable("ContinuityDrillEvaluationEntries");e.HasKey(r=>r.Id);e.HasIndex(r=>new{r.RecordId,r.Sequence}).IsUnique();e.HasIndex(r=>r.PreviousEntryId).IsUnique().HasFilter("PreviousEntryId IS NOT NULL");e.HasOne<ContinuityDrillEvaluationEntry>().WithMany().HasForeignKey(r=>r.PreviousEntryId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ContinuityDrillRecord>(e=>
            {
                e.ToTable("ContinuityDrillRecords");e.HasKey(r=>r.Id);e.Property(r=>r.Code).HasMaxLength(80);e.HasIndex(r=>r.Code).IsUnique();e.Property(r=>r.RevisionToken).IsConcurrencyToken();e.HasMany(r=>r.Entries).WithOne().HasForeignKey(r=>r.RecordId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ContinuityDrillEntry>(e=>
            {
                e.ToTable("ContinuityDrillEntries");e.HasKey(r=>r.Id);e.HasIndex(r=>new{r.RecordId,r.Sequence}).IsUnique();e.HasIndex(r=>r.PreviousEntryId).IsUnique().HasFilter("PreviousEntryId IS NOT NULL");e.HasOne<ContinuityDrillEntry>().WithMany().HasForeignKey(r=>r.PreviousEntryId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ServiceDisruptionRecord>(e=>
            {
                e.ToTable("ServiceDisruptionRecords");e.HasKey(r=>r.Id);e.Property(r=>r.Reference).HasMaxLength(80);e.HasIndex(r=>new{r.ServiceCalendarRecordId,r.Reference}).IsUnique();e.Property(r=>r.RevisionToken).IsConcurrencyToken();
                e.HasOne<ServiceCalendarRecord>().WithMany().HasForeignKey(r=>r.ServiceCalendarRecordId).OnDelete(DeleteBehavior.Restrict);e.HasMany(r=>r.Entries).WithOne().HasForeignKey(r=>r.RecordId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ServiceDisruptionEntry>(e=>
            {
                e.ToTable("ServiceDisruptionEntries");e.HasKey(r=>r.Id);e.HasIndex(r=>new{r.RecordId,r.Sequence}).IsUnique();e.HasIndex(r=>r.PreviousEntryId).IsUnique().HasFilter("PreviousEntryId IS NOT NULL");e.HasOne<ServiceDisruptionEntry>().WithMany().HasForeignKey(r=>r.PreviousEntryId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ServiceCalendarRecord>(e=>
            {
                e.ToTable("ServiceCalendarRecords");e.HasKey(r=>r.Id);e.Property(r=>r.Code).HasMaxLength(80);e.HasIndex(r=>r.Code).IsUnique();e.Property(r=>r.RevisionToken).IsConcurrencyToken();
                e.HasMany(r=>r.Entries).WithOne().HasForeignKey(r=>r.RecordId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<ServiceCalendarEntry>(e=>
            {
                e.ToTable("ServiceCalendarEntries");e.HasKey(r=>r.Id);e.HasIndex(r=>new{r.RecordId,r.Sequence}).IsUnique();e.HasIndex(r=>r.PreviousEntryId).IsUnique().HasFilter("PreviousEntryId IS NOT NULL");
                e.HasOne<ServiceCalendarEntry>().WithMany().HasForeignKey(r=>r.PreviousEntryId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<CriticalActivityRecord>(e =>
            {
                e.ToTable("CriticalActivityRecords"); e.HasKey(r=>r.Id);
                e.Property(r=>r.Code).HasMaxLength(80);e.HasIndex(r=>r.Code).IsUnique();
                e.Property(r=>r.RevisionToken).IsConcurrencyToken();
                e.HasMany(r=>r.Entries).WithOne().HasForeignKey(e=>e.RecordId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<CriticalActivityEntry>(e=>
            {
                e.ToTable("CriticalActivityEntries");e.HasKey(r=>r.Id);
                e.HasIndex(r=>new{r.RecordId,r.Sequence}).IsUnique();
                e.HasIndex(r=>r.PreviousEntryId).IsUnique().HasFilter("PreviousEntryId IS NOT NULL");
                e.HasOne<CriticalActivityEntry>().WithMany().HasForeignKey(r=>r.PreviousEntryId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<CapaCoverageRecord>(e =>
            {
                e.ToTable("CapaCoverageRecords"); e.HasKey(r => r.Id);
                e.HasIndex(r => new { r.PeriodFrom, r.PeriodTo, r.IncludeArchived }).IsUnique();
                e.Property(r => r.RevisionToken).IsConcurrencyToken();
                e.HasMany(r => r.Entries).WithOne().HasForeignKey(r => r.RecordId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<CapaCoverageEntry>(e =>
            {
                e.ToTable("CapaCoverageEntries"); e.HasKey(r => r.Id);
                e.HasIndex(r => new { r.RecordId, r.Sequence }).IsUnique();
                e.HasIndex(r => r.PreviousEntryId).IsUnique().HasFilter("PreviousEntryId IS NOT NULL");
                e.HasOne<CapaCoverageEntry>().WithMany().HasForeignKey(r => r.PreviousEntryId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<CapaPlanRecord>(e =>
            {
                e.ToTable("CapaPlanRecords"); e.HasKey(r => r.Id);
                e.HasIndex(r => r.CapaId).IsUnique(); e.Property(r => r.RevisionToken).IsConcurrencyToken();
                e.HasOne<CapaAction>().WithMany().HasForeignKey(r => r.CapaId).OnDelete(DeleteBehavior.Restrict);
                e.HasMany(r => r.Entries).WithOne().HasForeignKey(r => r.RecordId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<CapaPlanEntry>(e =>
            {
                e.ToTable("CapaPlanEntries"); e.HasKey(r => r.Id);
                e.HasIndex(r => new { r.RecordId, r.Sequence }).IsUnique();
                e.HasIndex(r => r.PreviousEntryId).IsUnique().HasFilter("PreviousEntryId IS NOT NULL");
                e.HasOne<CapaPlanEntry>().WithMany().HasForeignKey(r => r.PreviousEntryId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<EqaRoundReviewRecord>(e =>
            {
                e.ToTable("EqaRoundReviewRecords"); e.HasKey(r => r.Id);
                e.HasIndex(r => r.RoundId).IsUnique(); e.Property(r => r.RevisionToken).IsConcurrencyToken();
                e.HasOne<EQARound>().WithMany().HasForeignKey(r => r.RoundId).OnDelete(DeleteBehavior.Restrict);
                e.HasMany(r => r.Entries).WithOne().HasForeignKey(r => r.RecordId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<EqaRoundReviewEntry>(e =>
            {
                e.ToTable("EqaRoundReviewEntries"); e.HasKey(r => r.Id);
                e.HasIndex(r => new { r.RecordId, r.Sequence }).IsUnique();
                e.HasIndex(r => r.PreviousEntryId).IsUnique().HasFilter("PreviousEntryId IS NOT NULL");
                e.HasOne<EqaRoundReviewEntry>().WithMany().HasForeignKey(r => r.PreviousEntryId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<EqaCoverageEntry>(e =>
            {
                e.ToTable("EqaCoverageEntries"); e.HasKey(r => r.Id);
                e.HasIndex(r => new { r.RecordId, r.Sequence }).IsUnique();
                e.HasIndex(r => r.PreviousEntryId).IsUnique().HasFilter("PreviousEntryId IS NOT NULL");
                e.HasOne<EqaCoverageEntry>().WithMany().HasForeignKey(r => r.PreviousEntryId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<IqcScheduledSession>(e =>
            {
                e.ToTable("IqcScheduledSessions"); e.HasKey(s => s.Id);
                e.Property(s => s.RevisionToken).IsConcurrencyToken();
                e.HasIndex(s => new { s.EquipmentId, s.ScheduledDate }).IsUnique();
                e.HasMany(s => s.Facts).WithOne().HasForeignKey(f => f.SessionId).OnDelete(DeleteBehavior.Restrict);
                e.HasMany(s => s.Revisions).WithOne().HasForeignKey(r => r.SessionId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<Equipment>().WithMany().HasForeignKey(s => s.EquipmentId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<IqcSessionFact>(e =>
            {
                e.ToTable("IqcSessionFacts"); e.HasKey(f => f.Id);
                e.HasIndex(f => new { f.SessionId, f.Kind }).IsUnique().HasFilter("Kind NOT IN (0, 1)");
                e.HasIndex(f => new { f.SessionId, f.Kind, f.OccurredAtLocal }).IsUnique().HasFilter("Kind = 1");
                e.HasIndex(f => new { f.SessionId, f.ControlId, f.OccurredAtLocal }).IsUnique().HasFilter("Kind = 0");
            });
            modelBuilder.Entity<IqcSessionRevision>(e =>
            {
                e.ToTable("IqcSessionRevisions"); e.HasKey(r => r.Id);
                e.HasIndex(r => new { r.SessionId, r.Sequence }).IsUnique();
                e.HasIndex(r => r.PreviousEntryId).IsUnique().HasFilter("PreviousEntryId IS NOT NULL");
                e.HasOne<IqcSessionRevision>().WithMany().HasForeignKey(r => r.PreviousEntryId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<SystemSetting>(e =>
            {
                e.ToTable("SystemSettings");
                e.HasKey(s => s.Key);
                e.Property(s => s.Key).HasMaxLength(200);
                e.Property(s => s.Value).HasMaxLength(4000);
            });

            // Operational queries must agree with required principals' soft-delete filters.
            // Historical ledgers use explicit, permission-checked IgnoreQueryFilters queries;
            // never remove the master filters or change required foreign keys to hide this warning.
            modelBuilder.Entity<ControlledCopy>().HasQueryFilter(r => !r.Document!.IsDeleted);
            modelBuilder.Entity<DocumentReadingAssignment>().HasQueryFilter(r => !r.Document!.IsDeleted);
            modelBuilder.Entity<DocumentReviewRecord>().HasQueryFilter(r => !r.Document!.IsDeleted);
            modelBuilder.Entity<ControlledCopyReview>().HasQueryFilter(r => !r.Copy!.Document!.IsDeleted);
            modelBuilder.Entity<DocumentReadingAction>().HasQueryFilter(r => !r.Assignment!.Document!.IsDeleted);
            modelBuilder.Entity<DocumentReviewAction>().HasQueryFilter(r => !r.Record!.Document!.IsDeleted);
            modelBuilder.Entity<EquipmentAcceptance>().HasQueryFilter(r => !r.Equipment!.IsDeleted);
            modelBuilder.Entity<EquipmentAlert>().HasQueryFilter(r => !r.Equipment!.IsDeleted);
            modelBuilder.Entity<EquipmentCalibrationPlan>().HasQueryFilter(r => !r.Equipment!.IsDeleted);
            modelBuilder.Entity<EquipmentCalibrationRecord>().HasQueryFilter(r => !r.Equipment!.IsDeleted);
            modelBuilder.Entity<EquipmentDecommission>().HasQueryFilter(r => !r.Equipment!.IsDeleted);
            modelBuilder.Entity<EquipmentImpactAssessment>().HasQueryFilter(r => !r.Equipment!.IsDeleted);
            modelBuilder.Entity<EquipmentIncident>().HasQueryFilter(r => !r.Equipment!.IsDeleted);
            modelBuilder.Entity<EquipmentRepairRecord>().HasQueryFilter(r => !r.Equipment!.IsDeleted);
            modelBuilder.Entity<EquipmentStatusHistory>().HasQueryFilter(r => !r.Equipment!.IsDeleted);
            modelBuilder.Entity<InventoryMovement>().HasQueryFilter(r => !r.Reagent.IsDeleted);
            modelBuilder.Entity<SupplierEvaluation>().HasQueryFilter(r => !r.Supplier!.IsDeleted);

            if (Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
            {
                foreach (var entityType in modelBuilder.Model.GetEntityTypes())
                {
                    var rowVersionProp = entityType.FindProperty("RowVersion");
                    if (rowVersionProp != null)
                    {
                        rowVersionProp.IsConcurrencyToken = false;
                        rowVersionProp.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
                    }

                    foreach (var property in entityType.GetProperties())
                    {
                        if (property.ClrType == typeof(Guid))
                        {
                            property.SetValueConverter(new Microsoft.EntityFrameworkCore.Storage.ValueConversion.GuidToStringConverter());
                        }
                        else if (property.ClrType == typeof(Guid?))
                        {
                            property.SetValueConverter(new Microsoft.EntityFrameworkCore.Storage.ValueConversion.GuidToStringConverter());
                        }
                    }
                }
            }
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            GuardAmfeHistory();
            GuardIqcSessionHistory();
            var hasAuditLogs = ChangeTracker.Entries<AuditLog>().Any(e => e.State == EntityState.Added);
            if (_auditIntegrityKeyProvider != null)
            {
                AuditChainWriter.Guard(this);
                if (hasAuditLogs) return SaveProtectedChanges(acceptAllChangesOnSuccess);
            }
            if (hasAuditLogs)
            {
                AuditWriteLock.Wait();
                try
                {
                    CaptureSnapshots();
                    ApplyAuditHashChaining();
                    return base.SaveChanges(acceptAllChangesOnSuccess);
                }
                finally
                {
                    AuditWriteLock.Release();
                }
            }
            else
            {
                CaptureSnapshots();
                return base.SaveChanges(acceptAllChangesOnSuccess);
            }
        }

        public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            GuardAmfeHistory();
            GuardIqcSessionHistory();
            var hasAuditLogs = ChangeTracker.Entries<AuditLog>().Any(e => e.State == EntityState.Added);
            if (_auditIntegrityKeyProvider != null)
            {
                AuditChainWriter.Guard(this);
                if (hasAuditLogs) return await SaveProtectedChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            }
            if (hasAuditLogs)
            {
                await AuditWriteLock.WaitAsync(cancellationToken);
                try
                {
                    CaptureSnapshots();
                    await ApplyAuditHashChainingAsync();
                    return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
                }
                finally
                {
                    AuditWriteLock.Release();
                }
            }
            else
            {
                CaptureSnapshots();
                return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            }
        }

        private void GuardAmfeHistory()
        {
            ChangeTracker.DetectChanges();
            if (ChangeTracker.Entries<AmfeRevision>().Any(e => e.State is EntityState.Modified or EntityState.Deleted) ||
                ChangeTracker.Entries<AmfeRecord>().Any(e => e.State == EntityState.Deleted ||
                    e.State == EntityState.Modified && e.Properties.Any(p => p.IsModified && p.Metadata.Name != nameof(AmfeRecord.RevisionToken))))
                throw new InvalidOperationException("El historial AMFE es de solo anexado. Registre una nueva revisión; no edite ni elimine versiones anteriores.");
        }

        private void GuardIqcSessionHistory()
        {
            if (ChangeTracker.Entries<CocktailBatchComponent>().Any(e => e.State is EntityState.Modified or EntityState.Deleted)
                || ChangeTracker.Entries<CocktailBatchEvent>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
                throw new InvalidOperationException("Los componentes y actuaciones de cócteles son históricos; no se sobrescriben ni borran.");
            if (ChangeTracker.Entries<CocktailBatch>().Any(e => e.State == EntityState.Deleted ||
                e.State == EntityState.Modified && e.Properties.Any(p => p.IsModified && p.Metadata.Name != nameof(CocktailBatch.Status)
                    && p.Metadata.Name != nameof(CocktailBatch.RevisionToken) && p.Metadata.Name != nameof(CocktailBatch.RemainingVolumeUl))))
                throw new InvalidOperationException("La preparación del cóctel no se sobrescribe; registre otra preparación o una anulación.");
            if (ChangeTracker.Entries<CocktailRecipe>().Any(e => e.State == EntityState.Deleted ||
                e.State == EntityState.Modified && e.OriginalValues.GetValue<CocktailRecipeStatus>(nameof(CocktailRecipe.Status)) != CocktailRecipeStatus.DRAFT
                && e.Properties.Any(p => p.IsModified && p.Metadata.Name != nameof(CocktailRecipe.Status) && p.Metadata.Name != nameof(CocktailRecipe.RevisionToken))))
                throw new InvalidOperationException("Una receta aprobada conserva su definición. Prepare otra revisión.");
            if (ChangeTracker.Entries<ManualIndicatorEntry>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted))
                throw new InvalidOperationException("Los agregados manuales conservan cifras, reglas y firma; añada revisión o retirada sin sobrescribir.");
            if (ChangeTracker.Entries<MiniLisPackageReceipt>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
                throw new InvalidOperationException("Los recibos técnicos conservan el resultado de lectura y su firma; no se sobrescriben ni borran.");
            if (ChangeTracker.Entries<IndicatorSourceContractEntry>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
                throw new InvalidOperationException("Los contratos de fuentes conservan su historia; añada revisión o retirada sin sobrescribir.");
            if(ChangeTracker.Entries<CapaIndicatorCalculation>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted))
                throw new InvalidOperationException("Las capturas I-08 conservan fuente, definición, contraste y resultado; registre otra sin sobrescribir.");
            if(ChangeTracker.Entries<CriticalCoverageCalculation>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted))
                throw new InvalidOperationException("Las capturas I-09 conservan fuente, reglas, contraste y resultado; registre otra sin sobrescribir.");
            if(ChangeTracker.Entries<ServiceAvailabilityCalculation>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted))
                throw new InvalidOperationException("Los cálculos I-10 conservan entradas, revisión, reglas y resultado; registre otra captura sin sobrescribir.");
            if(ChangeTracker.Entries<ContinuityIndicatorCalculation>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted))
                throw new InvalidOperationException("Los cálculos provisionales conservan reglas, fuente y resultado; registre otro cálculo sin sobrescribir.");
            if(ChangeTracker.Entries<ContinuityReconciliationEntry>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)||ChangeTracker.Entries<ContinuityReconciliation>().Any(e=>e.State==EntityState.Deleted||e.State==EntityState.Modified&&e.Properties.Any(p=>p.IsModified&&p.Metadata.Name!=nameof(ContinuityReconciliation.RevisionToken))))
                throw new InvalidOperationException("La conciliación conserva periodo e historia: añada declaración/revisión o retirada sin sobrescribir.");
            if(ChangeTracker.Entries<ContingencyRecoveryEntry>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)||ChangeTracker.Entries<ContingencyRecoveryRecord>().Any(e=>e.State==EntityState.Deleted||e.State==EntityState.Modified&&e.Properties.Any(p=>p.IsModified&&p.Metadata.Name!=nameof(ContingencyRecoveryRecord.RevisionToken))))
                throw new InvalidOperationException("La recuperación conserva hechos e historia: añada revisión o retirada sin sobrescribir originales.");
            if(ChangeTracker.Entries<ContingencyFollowupEntry>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)||ChangeTracker.Entries<ContingencyFollowupRecord>().Any(e=>e.State==EntityState.Deleted||e.State==EntityState.Modified&&e.Properties.Any(p=>p.IsModified&&p.Metadata.Name!=nameof(ContingencyFollowupRecord.RevisionToken))))
                throw new InvalidOperationException("El seguimiento conserva original e historia: añada revisión o retirada sin borrar originales.");
            if(ChangeTracker.Entries<ContinuityDrillEvaluationEntry>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)||ChangeTracker.Entries<ContinuityDrillEvaluation>().Any(e=>e.State==EntityState.Deleted||e.State==EntityState.Modified&&e.Properties.Any(p=>p.IsModified&&p.Metadata.Name!=nameof(ContinuityDrillEvaluation.RevisionToken))))
                throw new InvalidOperationException("La evaluación conserva hechos y revisiones: añada una entrada, no edite ni borre originales.");
            if(ChangeTracker.Entries<ContinuityDrillEntry>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)||ChangeTracker.Entries<ContinuityDrillRecord>().Any(e=>e.State==EntityState.Deleted||e.State==EntityState.Modified&&e.Properties.Any(p=>p.IsModified&&p.Metadata.Name!=nameof(ContinuityDrillRecord.RevisionToken))))
                throw new InvalidOperationException("Los planes conservan originales e historia: añada revisión o retirada.");
            if(ChangeTracker.Entries<ServiceDisruptionEntry>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)||ChangeTracker.Entries<ServiceDisruptionRecord>().Any(e=>e.State==EntityState.Deleted||e.State==EntityState.Modified&&e.Properties.Any(p=>p.IsModified&&p.Metadata.Name!=nameof(ServiceDisruptionRecord.RevisionToken))))
                throw new InvalidOperationException("Las interrupciones conservan su historia; añada revisión o retirada, no altere originales.");
            if(ChangeTracker.Entries<ServiceCalendarEntry>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)
                ||ChangeTracker.Entries<ServiceCalendarRecord>().Any(e=>e.State==EntityState.Deleted||e.State==EntityState.Modified&&e.Properties.Any(p=>p.IsModified&&p.Metadata.Name!=nameof(ServiceCalendarRecord.RevisionToken))))
                throw new InvalidOperationException("El calendario de prestaciones conserva su historia; registre revisión o retirada, no altere originales.");
            if(ChangeTracker.Entries<CriticalActivityEntry>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)
                ||ChangeTracker.Entries<CriticalActivityRecord>().Any(e=>e.State==EntityState.Deleted
                    ||e.State==EntityState.Modified&&e.Properties.Any(p=>p.IsModified&&p.Metadata.Name!=nameof(CriticalActivityRecord.RevisionToken))))
                throw new InvalidOperationException("Las actividades críticas conservan sus requisitos e historia; añada revisión o retirada, no altere originales.");
            if (ChangeTracker.Entries<CapaCoverageEntry>().Any(e => e.State is EntityState.Modified or EntityState.Deleted)
                || ChangeTracker.Entries<CapaCoverageRecord>().Any(e => e.State == EntityState.Deleted
                    || e.State == EntityState.Modified && e.Properties.Any(p => p.IsModified && p.Metadata.Name != nameof(CapaCoverageRecord.RevisionToken))))
                throw new InvalidOperationException("La revisión de inventario CAPA se conserva: registre nueva revisión o retirada documentada, no cambie originales.");
            if (ChangeTracker.Entries<CapaPlanEntry>().Any(e => e.State is EntityState.Modified or EntityState.Deleted)
                || ChangeTracker.Entries<CapaPlanRecord>().Any(e => e.State == EntityState.Deleted
                    || e.State == EntityState.Modified && e.Properties.Any(p => p.IsModified && p.Metadata.Name != nameof(CapaPlanRecord.RevisionToken))))
                throw new InvalidOperationException("El control de plazos CAPA conserva los originales: añada una nueva entrada.");
            if (ChangeTracker.Entries<EqaRoundReviewEntry>().Any(e => e.State is EntityState.Modified or EntityState.Deleted)
                || ChangeTracker.Entries<EqaRoundReviewRecord>().Any(e => e.State == EntityState.Deleted
                    || e.State == EntityState.Modified && e.Properties.Any(p => p.IsModified && p.Metadata.Name != nameof(EqaRoundReviewRecord.RevisionToken))))
                throw new InvalidOperationException("Las decisiones de evaluabilidad EQA se conservan: añada una nueva entrada, no altere ni elimine originales.");
            if (ChangeTracker.Entries<EqaCoverageEntry>().Any(e => e.State is EntityState.Modified or EntityState.Deleted)
                || ChangeTracker.Entries<EqaCoverageRecord>().Any(e => e.State == EntityState.Deleted
                    || e.State == EntityState.Modified && e.Properties.Any(p => p.IsModified && p.Metadata.Name != nameof(EqaCoverageRecord.RevisionToken))))
                throw new InvalidOperationException("El historial de cobertura EQA se conserva: añada una nueva entrada, no altere ni elimine originales.");
            if (ChangeTracker.Entries<IqcSessionRevision>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
                throw new InvalidOperationException("El historial de enmiendas IQC no se modifica ni se borra.");
            var factParents = ChangeTracker.Entries<IqcSessionFact>().Where(e => e.State == EntityState.Added).Select(e => e.Entity.SessionId).Distinct().ToArray();
            if (factParents.Length > 0 && (IqcSessionRevisions.AsNoTracking().Any(r => factParents.Contains(r.SessionId)) || ChangeTracker.Entries<IqcSessionRevision>().Any(e => e.State == EntityState.Added && factParents.Contains(e.Entity.SessionId))))
                throw new InvalidOperationException("Tras una enmienda, los nuevos hechos se conservan en el historial versionado, no en los originales.");
            if (ChangeTracker.Entries<IqcSessionFact>().Any(e => e.State is EntityState.Modified or EntityState.Deleted)
                || ChangeTracker.Entries<IqcScheduledSession>().Any(e => e.State == EntityState.Deleted || e.State == EntityState.Modified && e.Properties.Any(p => p.IsModified && p.Metadata.Name != nameof(IqcScheduledSession.RevisionToken))))
                throw new InvalidOperationException("Los planes y hechos IQC originales no se sobrescriben ni se borran. Se requiere un circuito de enmienda trazable.");
        }

        private int SaveProtectedChanges(bool accept)
        {
            // SQLite's serializable transaction takes the database write reservation before
            // reading the tail. This serializes independent processes, not just one web host.
            using var owned = Database.CurrentTransaction == null ? Database.BeginTransaction(System.Data.IsolationLevel.Serializable) : null;
            var known = ChangeTracker.Entries<AuditChainLink>().Select(e => e.Entity.AuditLogId).ToHashSet();
            try
            {
                CaptureSnapshots(); AuditChainWriter.Append(this, _auditIntegrityKeyProvider!);
                var count = base.SaveChanges(owned == null && accept);
                if (owned != null) { owned.Commit(); if (accept) ChangeTracker.AcceptAllChanges(); }
                return count;
            }
            catch
            {
                owned?.Rollback();
                foreach (var entry in ChangeTracker.Entries<AuditChainLink>().Where(e => !known.Contains(e.Entity.AuditLogId)).ToList()) entry.State = EntityState.Detached;
                throw;
            }
        }
        private async Task<int> SaveProtectedChangesAsync(bool accept, CancellationToken ct)
        {
            await using var owned = Database.CurrentTransaction == null ? await Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct) : null;
            var known = ChangeTracker.Entries<AuditChainLink>().Select(e => e.Entity.AuditLogId).ToHashSet();
            try
            {
                CaptureSnapshots(); await AuditChainWriter.AppendAsync(this, _auditIntegrityKeyProvider!, ct);
                var count = await base.SaveChangesAsync(owned == null && accept, ct);
                if (owned != null) { await owned.CommitAsync(ct); if (accept) ChangeTracker.AcceptAllChanges(); }
                return count;
            }
            catch
            {
                if (owned != null) await owned.RollbackAsync(CancellationToken.None);
                foreach (var entry in ChangeTracker.Entries<AuditChainLink>().Where(e => !known.Contains(e.Entity.AuditLogId)).ToList()) entry.State = EntityState.Detached;
                throw;
            }
        }

        private void CaptureSnapshots()
        {
            var newLogs = ChangeTracker.Entries<AuditLog>()
                .Where(e => e.State == EntityState.Added)
                .Select(e => e.Entity)
                .ToList();

            if (!newLogs.Any()) return;

            foreach (var log in newLogs)
            {
                if (log.EntityId == null || log.EntityId == Guid.Empty) continue;

                var matchedEntry = ChangeTracker.Entries()
                    .FirstOrDefault(e => e.Entity is not AuditLog && 
                                         (e.Entity.GetType().Name == log.EntityType || e.Entity.GetType().BaseType?.Name == log.EntityType) && 
                                         GetEntityId(e.Entity) == log.EntityId);

                if (matchedEntry != null)
                {
                    // If modified or deleted, capture original values (before state)
                    if (matchedEntry.State == EntityState.Modified || matchedEntry.State == EntityState.Deleted)
                    {
                        var beforeDict = new Dictionary<string, object?>();
                        foreach (var prop in matchedEntry.OriginalValues.Properties)
                        {
                            beforeDict[prop.Name] = matchedEntry.OriginalValues[prop];
                        }
                        log.BeforeSnapshot = System.Text.Json.JsonSerializer.Serialize(beforeDict);
                    }

                    // If added or modified, capture current values (after state)
                    if (matchedEntry.State == EntityState.Added || matchedEntry.State == EntityState.Modified)
                    {
                        var afterDict = new Dictionary<string, object?>();
                        foreach (var prop in matchedEntry.CurrentValues.Properties)
                        {
                            afterDict[prop.Name] = matchedEntry.CurrentValues[prop];
                        }
                        log.AfterSnapshot = System.Text.Json.JsonSerializer.Serialize(afterDict);
                    }

                    // Map RevocationReason to Reason if present
                    var revocationProp = matchedEntry.Entity.GetType().GetProperty("RevocationReason");
                    if (revocationProp != null)
                    {
                        var reasonVal = revocationProp.GetValue(matchedEntry.Entity) as string;
                        if (!string.IsNullOrEmpty(reasonVal))
                        {
                            log.Reason = reasonVal;
                        }
                    }
                }
            }
        }

        private Guid? GetEntityId(object entity)
        {
            var prop = entity.GetType().GetProperty("Id");
            if (prop != null)
            {
                var val = prop.GetValue(entity);
                if (val is Guid guidVal) return guidVal;
            }
            return null;
        }

        private void ApplyAuditHashChaining()
        {
            var newLogs = ChangeTracker.Entries<AuditLog>()
                .Where(e => e.State == EntityState.Added)
                .Select(e => e.Entity)
                .OrderBy(l => l.Timestamp)
                .ThenBy(l => l.Id)
                .ToList();

            if (!newLogs.Any()) return;

            if (AuditChainLinks.Any() || AuditLogs.Any(l => l.IntegrityVersion >= 3)) throw new InvalidOperationException("Esta base requiere la clave externa para anexar auditoría.");
            var lastLog = AuditLogs.AsNoTracking().OrderByDescending(l => l.Timestamp).ThenByDescending(l => l.Id).FirstOrDefault();
            CheckLegacyAppendOrder(lastLog, newLogs);
            string lastHash = lastLog?.IntegrityHash ?? string.Empty;

            foreach (var log in newLogs)
            {
                log.IntegrityVersion = 2;
                var payload = log.IntegrityVersion >= 2
                    ? AuditLog.BuildPayloadV2(lastHash, log)
                    : AuditLog.BuildPayload(lastHash, log);
                if (_auditIntegrityKeyProvider is not null)
                {
                    var bytes = System.Text.Encoding.UTF8.GetBytes(payload);
                    var hashBytes = System.Security.Cryptography.HMACSHA256.HashData(_auditIntegrityKeyProvider.PrimaryKey, bytes);
                    log.IntegrityHash = Convert.ToHexString(hashBytes).ToLowerInvariant();
                }
                else
                {
                    var hashBytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(payload));
                    log.IntegrityHash = Convert.ToHexString(hashBytes).ToLowerInvariant();
                }
                lastHash = log.IntegrityHash;
            }
        }

        private async Task ApplyAuditHashChainingAsync()
        {
            var newLogs = ChangeTracker.Entries<AuditLog>()
                .Where(e => e.State == EntityState.Added)
                .Select(e => e.Entity)
                .OrderBy(l => l.Timestamp)
                .ThenBy(l => l.Id)
                .ToList();

            if (!newLogs.Any()) return;

            if (await AuditChainLinks.AnyAsync() || await AuditLogs.AnyAsync(l => l.IntegrityVersion >= 3)) throw new InvalidOperationException("Esta base requiere la clave externa para anexar auditoría.");
            var lastLog = await AuditLogs.AsNoTracking().OrderByDescending(l => l.Timestamp).ThenByDescending(l => l.Id).FirstOrDefaultAsync();
            CheckLegacyAppendOrder(lastLog, newLogs);
            string lastHash = lastLog?.IntegrityHash ?? string.Empty;

            foreach (var log in newLogs)
            {
                log.IntegrityVersion = 2;
                var payload = log.IntegrityVersion >= 2
                    ? AuditLog.BuildPayloadV2(lastHash, log)
                    : AuditLog.BuildPayload(lastHash, log);
                if (_auditIntegrityKeyProvider is not null)
                {
                    var bytes = System.Text.Encoding.UTF8.GetBytes(payload);
                    var hashBytes = System.Security.Cryptography.HMACSHA256.HashData(_auditIntegrityKeyProvider.PrimaryKey, bytes);
                    log.IntegrityHash = Convert.ToHexString(hashBytes).ToLowerInvariant();
                }
                else
                {
                    var hashBytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(payload));
                    log.IntegrityHash = Convert.ToHexString(hashBytes).ToLowerInvariant();
                }
                lastHash = log.IntegrityHash;
            }
        }
        private static void CheckLegacyAppendOrder(AuditLog? last, IReadOnlyList<AuditLog> pending)
        {
            if (last == null) return;
            if (pending.Any(l => l.Timestamp < last.Timestamp || l.Timestamp == last.Timestamp && l.Id.CompareTo(last.Id) <= 0))
                throw new InvalidOperationException("No puede insertar eventos anteriores en una cadena antigua sin orden autenticado. Configure la clave y el circuito de recuperación.");
        }
    }
}
