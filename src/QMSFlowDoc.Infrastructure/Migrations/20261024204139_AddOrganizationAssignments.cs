using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOrganizationAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrganizationAssignments",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    RecordNumber = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    Version = table.Column<int>(type: "INTEGER", nullable: false),
                    TemplateVersion = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    PreviousAssignmentId = table.Column<string>(type: "TEXT", nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    Type = table.Column<int>(type: "INTEGER", nullable: false),
                    FunctionName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    AuthorityScope = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    Duties = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    Limitations = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: true),
                    SubstitutionReason = table.Column<string>(type: "TEXT", nullable: true),
                    AppointmentReference = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    HolderStaffId = table.Column<string>(type: "TEXT", nullable: false),
                    HolderName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    SubstituteStaffId = table.Column<string>(type: "TEXT", nullable: true),
                    SubstituteName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    EffectiveFrom = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EffectiveUntil = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ReviewDueDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    HolderAcceptedOn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    SubstituteAcceptedOn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    AppointmentEvidenceVersionId = table.Column<string>(type: "TEXT", nullable: true),
                    HolderAcceptanceVersionId = table.Column<string>(type: "TEXT", nullable: true),
                    SubstituteAcceptanceVersionId = table.Column<string>(type: "TEXT", nullable: true),
                    EvidenceSnapshot = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ChangeReason = table.Column<string>(type: "TEXT", nullable: true),
                    ApprovedByUserId = table.Column<string>(type: "TEXT", nullable: true),
                    ApprovedByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ApprovalNotes = table.Column<string>(type: "TEXT", nullable: true),
                    EndReason = table.Column<string>(type: "TEXT", nullable: true),
                    EndedByName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    EndedAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrganizationAssignments_DocumentVersions_AppointmentEvidenceVersionId",
                        column: x => x.AppointmentEvidenceVersionId,
                        principalTable: "DocumentVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrganizationAssignments_DocumentVersions_HolderAcceptanceVersionId",
                        column: x => x.HolderAcceptanceVersionId,
                        principalTable: "DocumentVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrganizationAssignments_DocumentVersions_SubstituteAcceptanceVersionId",
                        column: x => x.SubstituteAcceptanceVersionId,
                        principalTable: "DocumentVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrganizationAssignments_OrganizationAssignments_PreviousAssignmentId",
                        column: x => x.PreviousAssignmentId,
                        principalTable: "OrganizationAssignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrganizationAssignments_StaffProfiles_HolderStaffId",
                        column: x => x.HolderStaffId,
                        principalTable: "StaffProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrganizationAssignments_StaffProfiles_SubstituteStaffId",
                        column: x => x.SubstituteStaffId,
                        principalTable: "StaffProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationAssignments_AppointmentEvidenceVersionId",
                table: "OrganizationAssignments",
                column: "AppointmentEvidenceVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationAssignments_HolderAcceptanceVersionId",
                table: "OrganizationAssignments",
                column: "HolderAcceptanceVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationAssignments_HolderStaffId",
                table: "OrganizationAssignments",
                column: "HolderStaffId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationAssignments_PreviousAssignmentId",
                table: "OrganizationAssignments",
                column: "PreviousAssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationAssignments_RecordNumber_Version",
                table: "OrganizationAssignments",
                columns: new[] { "RecordNumber", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationAssignments_SubstituteAcceptanceVersionId",
                table: "OrganizationAssignments",
                column: "SubstituteAcceptanceVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationAssignments_SubstituteStaffId",
                table: "OrganizationAssignments",
                column: "SubstituteStaffId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrganizationAssignments");
        }
    }
}
