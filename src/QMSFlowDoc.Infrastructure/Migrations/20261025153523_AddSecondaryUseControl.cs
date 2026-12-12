using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSecondaryUseControl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SecondaryUseCases",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    CaseNumber = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    Version = table.Column<int>(type: "INTEGER", nullable: false),
                    PreviousCaseId = table.Column<string>(type: "TEXT", nullable: true),
                    Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    TemplateVersion = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    PlanJson = table.Column<string>(type: "TEXT", nullable: false),
                    RequesterUserId = table.Column<string>(type: "TEXT", nullable: false),
                    RequesterName = table.Column<string>(type: "TEXT", nullable: false),
                    ParticipantUsersJson = table.Column<string>(type: "TEXT", nullable: false),
                    ParticipantsSnapshot = table.Column<string>(type: "TEXT", nullable: true),
                    AuthorisationEvidenceSnapshot = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedByName = table.Column<string>(type: "TEXT", nullable: false),
                    ChangeReason = table.Column<string>(type: "TEXT", nullable: false),
                    AuthorisedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    AuthorisedByName = table.Column<string>(type: "TEXT", nullable: true),
                    AuthorisationNotes = table.Column<string>(type: "TEXT", nullable: true),
                    EndedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    EndedByName = table.Column<string>(type: "TEXT", nullable: true),
                    EndReason = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecondaryUseCases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SecondaryUseCases_SecondaryUseCases_PreviousCaseId",
                        column: x => x.PreviousCaseId,
                        principalTable: "SecondaryUseCases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SecondaryUseBatches",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    CaseId = table.Column<string>(type: "TEXT", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    DataJson = table.Column<string>(type: "TEXT", nullable: false),
                    PreparedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    PreparedByName = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CheckedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CheckedByUserId = table.Column<string>(type: "TEXT", nullable: true),
                    CheckedByName = table.Column<string>(type: "TEXT", nullable: true),
                    ReleasedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ReleasedByName = table.Column<string>(type: "TEXT", nullable: true),
                    ReleaseDecision = table.Column<string>(type: "TEXT", nullable: true),
                    BlockedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    BlockedByName = table.Column<string>(type: "TEXT", nullable: true),
                    BlockReason = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecondaryUseBatches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SecondaryUseBatches_SecondaryUseCases_CaseId",
                        column: x => x.CaseId,
                        principalTable: "SecondaryUseCases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SecondaryUseEvents",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    CaseId = table.Column<string>(type: "TEXT", nullable: false),
                    BatchId = table.Column<string>(type: "TEXT", nullable: false),
                    DataJson = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RecordedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedByName = table.Column<string>(type: "TEXT", nullable: false),
                    VoidedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    VoidedByName = table.Column<string>(type: "TEXT", nullable: true),
                    VoidReason = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecondaryUseEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SecondaryUseEvents_SecondaryUseBatches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "SecondaryUseBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SecondaryUseEvents_SecondaryUseCases_CaseId",
                        column: x => x.CaseId,
                        principalTable: "SecondaryUseCases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SecondaryUseBatches_CaseId_Code",
                table: "SecondaryUseBatches",
                columns: new[] { "CaseId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SecondaryUseCases_CaseNumber_Version",
                table: "SecondaryUseCases",
                columns: new[] { "CaseNumber", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SecondaryUseCases_PreviousCaseId",
                table: "SecondaryUseCases",
                column: "PreviousCaseId");

            migrationBuilder.CreateIndex(
                name: "IX_SecondaryUseCases_RequesterUserId_Status",
                table: "SecondaryUseCases",
                columns: new[] { "RequesterUserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_SecondaryUseEvents_BatchId",
                table: "SecondaryUseEvents",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_SecondaryUseEvents_CaseId",
                table: "SecondaryUseEvents",
                column: "CaseId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SecondaryUseEvents");

            migrationBuilder.DropTable(
                name: "SecondaryUseBatches");

            migrationBuilder.DropTable(
                name: "SecondaryUseCases");
        }
    }
}
