using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddIqcSessionRevisions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "IqcSessionRevisions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    SessionId = table.Column<string>(type: "TEXT", nullable: false),
                    Sequence = table.Column<int>(type: "INTEGER", nullable: false),
                    PreviousEntryId = table.Column<string>(type: "TEXT", nullable: true),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    TargetFactId = table.Column<string>(type: "TEXT", nullable: true),
                    StateSchemaVersion = table.Column<int>(type: "INTEGER", nullable: false),
                    StateJson = table.Column<string>(type: "TEXT", nullable: false),
                    BeforeHash = table.Column<string>(type: "TEXT", nullable: false),
                    IdentityHash = table.Column<string>(type: "TEXT", nullable: false),
                    AfterHash = table.Column<string>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: false),
                    EvidenceReference = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RecordedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedByName = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IqcSessionRevisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IqcSessionRevisions_IqcScheduledSessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "IqcScheduledSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IqcSessionRevisions_IqcSessionRevisions_PreviousEntryId",
                        column: x => x.PreviousEntryId,
                        principalTable: "IqcSessionRevisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IqcSessionRevisions_PreviousEntryId",
                table: "IqcSessionRevisions",
                column: "PreviousEntryId",
                unique: true,
                filter: "PreviousEntryId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_IqcSessionRevisions_SessionId_Sequence",
                table: "IqcSessionRevisions",
                columns: new[] { "SessionId", "Sequence" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE TEMP TABLE __QmsIqcRevisionDownGuard (Count INTEGER CHECK (Count = 0)); INSERT INTO __QmsIqcRevisionDownGuard SELECT COUNT(*) FROM IqcSessionRevisions; DROP TABLE __QmsIqcRevisionDownGuard;");
            migrationBuilder.DropTable(
                name: "IqcSessionRevisions");
        }
    }
}
