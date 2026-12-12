using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddIqcScheduledSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "IqcScheduledSessions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    EquipmentId = table.Column<string>(type: "TEXT", nullable: false),
                    EquipmentLabel = table.Column<string>(type: "TEXT", nullable: false),
                    ScheduledDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    QcRequiredBeforeLocal = table.Column<DateTime>(type: "TEXT", nullable: false),
                    TimeZoneId = table.Column<string>(type: "TEXT", nullable: false),
                    ProcedureReference = table.Column<string>(type: "TEXT", nullable: false),
                    RequiredControlsJson = table.Column<string>(type: "TEXT", nullable: false),
                    PlanningEvidence = table.Column<string>(type: "TEXT", nullable: false),
                    PlanningNotes = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedByName = table.Column<string>(type: "TEXT", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IqcScheduledSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IqcScheduledSessions_Equipments_EquipmentId",
                        column: x => x.EquipmentId,
                        principalTable: "Equipments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IqcSessionFacts",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    SessionId = table.Column<string>(type: "TEXT", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    ControlId = table.Column<string>(type: "TEXT", nullable: true),
                    OccurredAtLocal = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ValidUntilLocal = table.Column<DateTime>(type: "TEXT", nullable: true),
                    EndAtLocal = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Outcome = table.Column<int>(type: "INTEGER", nullable: true),
                    EvidenceReference = table.Column<string>(type: "TEXT", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RecordedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedByName = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IqcSessionFacts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IqcSessionFacts_IqcScheduledSessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "IqcScheduledSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IqcScheduledSessions_EquipmentId_ScheduledDate",
                table: "IqcScheduledSessions",
                columns: new[] { "EquipmentId", "ScheduledDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IqcSessionFacts_SessionId_ControlId_OccurredAtLocal",
                table: "IqcSessionFacts",
                columns: new[] { "SessionId", "ControlId", "OccurredAtLocal" },
                unique: true,
                filter: "Kind = 0");

            migrationBuilder.CreateIndex(
                name: "IX_IqcSessionFacts_SessionId_Kind",
                table: "IqcSessionFacts",
                columns: new[] { "SessionId", "Kind" },
                unique: true,
                filter: "Kind NOT IN (0, 1)");

            migrationBuilder.CreateIndex(
                name: "IX_IqcSessionFacts_SessionId_Kind_OccurredAtLocal",
                table: "IqcSessionFacts",
                columns: new[] { "SessionId", "Kind", "OccurredAtLocal" },
                unique: true,
                filter: "Kind = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE TEMP TABLE __QmsIqcSessionDownGuard (Count INTEGER CHECK (Count = 0)); INSERT INTO __QmsIqcSessionDownGuard SELECT (SELECT COUNT(*) FROM IqcScheduledSessions) + (SELECT COUNT(*) FROM IqcSessionFacts); DROP TABLE __QmsIqcSessionDownGuard;");
            migrationBuilder.DropTable(
                name: "IqcSessionFacts");

            migrationBuilder.DropTable(
                name: "IqcScheduledSessions");
        }
    }
}
