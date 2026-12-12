using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCapaCoverageReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CapaCoverageRecords",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    PeriodFrom = table.Column<DateTime>(type: "TEXT", nullable: false),
                    PeriodTo = table.Column<DateTime>(type: "TEXT", nullable: false),
                    IncludeArchived = table.Column<bool>(type: "INTEGER", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaCoverageRecords", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CapaCoverageEntries",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    RecordId = table.Column<string>(type: "TEXT", nullable: false),
                    Sequence = table.Column<int>(type: "INTEGER", nullable: false),
                    PreviousEntryId = table.Column<string>(type: "TEXT", nullable: true),
                    TargetEntryId = table.Column<string>(type: "TEXT", nullable: true),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    FormJson = table.Column<string>(type: "TEXT", nullable: false),
                    SnapshotJson = table.Column<string>(type: "TEXT", nullable: false),
                    EvidenceJson = table.Column<string>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RecordedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedByName = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapaCoverageEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CapaCoverageEntries_CapaCoverageEntries_PreviousEntryId",
                        column: x => x.PreviousEntryId,
                        principalTable: "CapaCoverageEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CapaCoverageEntries_CapaCoverageRecords_RecordId",
                        column: x => x.RecordId,
                        principalTable: "CapaCoverageRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CapaCoverageEntries_PreviousEntryId",
                table: "CapaCoverageEntries",
                column: "PreviousEntryId",
                unique: true,
                filter: "PreviousEntryId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CapaCoverageEntries_RecordId_Sequence",
                table: "CapaCoverageEntries",
                columns: new[] { "RecordId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CapaCoverageRecords_PeriodFrom_PeriodTo_IncludeArchived",
                table: "CapaCoverageRecords",
                columns: new[] { "PeriodFrom", "PeriodTo", "IncludeArchived" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CapaCoverageEntries");

            migrationBuilder.DropTable(
                name: "CapaCoverageRecords");
        }
    }
}
