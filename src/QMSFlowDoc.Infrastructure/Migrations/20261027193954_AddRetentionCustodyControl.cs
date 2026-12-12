using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddRetentionCustodyControl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RetentionRules",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Version = table.Column<int>(type: "INTEGER", nullable: false),
                    Slot = table.Column<string>(type: "TEXT", nullable: true),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    DataJson = table.Column<string>(type: "TEXT", nullable: false),
                    DefinitionHash = table.Column<string>(type: "TEXT", nullable: false),
                    NextReviewOn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedByName = table.Column<string>(type: "TEXT", nullable: false),
                    ApprovedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ApprovedByName = table.Column<string>(type: "TEXT", nullable: true),
                    ApprovedByUserId = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RetentionRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RetentionCases",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    RecordNumber = table.Column<string>(type: "TEXT", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    InitialRuleId = table.Column<string>(type: "TEXT", nullable: false),
                    RuleId = table.Column<string>(type: "TEXT", nullable: false),
                    RuleSnapshot = table.Column<string>(type: "TEXT", nullable: false),
                    DataJson = table.Column<string>(type: "TEXT", nullable: false),
                    DefinitionHash = table.Column<string>(type: "TEXT", nullable: false),
                    DocumentVersionId = table.Column<string>(type: "TEXT", nullable: true),
                    SourceKey = table.Column<string>(type: "TEXT", nullable: false),
                    Slot = table.Column<string>(type: "TEXT", nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    RetainThrough = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedByName = table.Column<string>(type: "TEXT", nullable: false),
                    CustodyConfirmedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CustodyConfirmedByName = table.Column<string>(type: "TEXT", nullable: true),
                    ActiveAuthorizationId = table.Column<string>(type: "TEXT", nullable: true),
                    AuthorizationJson = table.Column<string>(type: "TEXT", nullable: true),
                    ExecutionJson = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RetentionCases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RetentionCases_DocumentVersions_DocumentVersionId",
                        column: x => x.DocumentVersionId,
                        principalTable: "DocumentVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RetentionCases_RetentionRules_InitialRuleId",
                        column: x => x.InitialRuleId,
                        principalTable: "RetentionRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RetentionCases_RetentionRules_RuleId",
                        column: x => x.RuleId,
                        principalTable: "RetentionRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RetentionActions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    RuleId = table.Column<string>(type: "TEXT", nullable: true),
                    CaseId = table.Column<string>(type: "TEXT", nullable: true),
                    Kind = table.Column<string>(type: "TEXT", nullable: false),
                    Details = table.Column<string>(type: "TEXT", nullable: false),
                    PayloadJson = table.Column<string>(type: "TEXT", nullable: true),
                    At = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UserId = table.Column<string>(type: "TEXT", nullable: false),
                    UserName = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RetentionActions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RetentionActions_RetentionCases_CaseId",
                        column: x => x.CaseId,
                        principalTable: "RetentionCases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RetentionActions_RetentionRules_RuleId",
                        column: x => x.RuleId,
                        principalTable: "RetentionRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RetentionHolds",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    CaseId = table.Column<string>(type: "TEXT", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedByName = table.Column<string>(type: "TEXT", nullable: false),
                    ReleasedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ReleasedByName = table.Column<string>(type: "TEXT", nullable: true),
                    ReleaseEvidenceJson = table.Column<string>(type: "TEXT", nullable: true),
                    ReleaseReason = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RetentionHolds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RetentionHolds_RetentionCases_CaseId",
                        column: x => x.CaseId,
                        principalTable: "RetentionCases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RetentionActions_CaseId",
                table: "RetentionActions",
                column: "CaseId");

            migrationBuilder.CreateIndex(
                name: "IX_RetentionActions_RuleId",
                table: "RetentionActions",
                column: "RuleId");

            migrationBuilder.CreateIndex(
                name: "IX_RetentionCases_DocumentVersionId",
                table: "RetentionCases",
                column: "DocumentVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_RetentionCases_InitialRuleId",
                table: "RetentionCases",
                column: "InitialRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_RetentionCases_RecordNumber",
                table: "RetentionCases",
                column: "RecordNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RetentionCases_RuleId",
                table: "RetentionCases",
                column: "RuleId");

            migrationBuilder.CreateIndex(
                name: "IX_RetentionCases_SourceKey_Slot",
                table: "RetentionCases",
                columns: new[] { "SourceKey", "Slot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RetentionHolds_CaseId",
                table: "RetentionHolds",
                column: "CaseId");

            migrationBuilder.CreateIndex(
                name: "IX_RetentionRules_Code_Slot",
                table: "RetentionRules",
                columns: new[] { "Code", "Slot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RetentionRules_Code_Version",
                table: "RetentionRules",
                columns: new[] { "Code", "Version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TEMP TABLE "__QmsRetentionDownGuard" (RecordCount INTEGER CONSTRAINT Retention_history_cannot_be_discarded CHECK (RecordCount = 0));
                INSERT INTO "__QmsRetentionDownGuard" SELECT COUNT(*) FROM "RetentionRules";
                INSERT INTO "__QmsRetentionDownGuard" SELECT COUNT(*) FROM "RetentionCases";
                INSERT INTO "__QmsRetentionDownGuard" SELECT COUNT(*) FROM "RetentionHolds";
                INSERT INTO "__QmsRetentionDownGuard" SELECT COUNT(*) FROM "RetentionActions";
                DROP TABLE "__QmsRetentionDownGuard";
                """);
            migrationBuilder.DropTable(
                name: "RetentionActions");

            migrationBuilder.DropTable(
                name: "RetentionHolds");

            migrationBuilder.DropTable(
                name: "RetentionCases");

            migrationBuilder.DropTable(
                name: "RetentionRules");
        }
    }
}
