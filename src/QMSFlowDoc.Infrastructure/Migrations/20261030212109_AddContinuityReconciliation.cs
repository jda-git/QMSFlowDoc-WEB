using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddContinuityReconciliation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ContinuityReconciliations",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    From = table.Column<DateTime>(type: "TEXT", nullable: false),
                    To = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContinuityReconciliations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ContinuityReconciliationEntries",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    RecordId = table.Column<string>(type: "TEXT", nullable: false),
                    Sequence = table.Column<int>(type: "INTEGER", nullable: false),
                    PreviousEntryId = table.Column<string>(type: "TEXT", nullable: true),
                    TargetEntryId = table.Column<string>(type: "TEXT", nullable: true),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    FormJson = table.Column<string>(type: "TEXT", nullable: false),
                    SourceJson = table.Column<string>(type: "TEXT", nullable: false),
                    EvidenceJson = table.Column<string>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RecordedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedByName = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContinuityReconciliationEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContinuityReconciliationEntries_ContinuityReconciliationEntries_PreviousEntryId",
                        column: x => x.PreviousEntryId,
                        principalTable: "ContinuityReconciliationEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ContinuityReconciliationEntries_ContinuityReconciliations_RecordId",
                        column: x => x.RecordId,
                        principalTable: "ContinuityReconciliations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContinuityReconciliationEntries_PreviousEntryId",
                table: "ContinuityReconciliationEntries",
                column: "PreviousEntryId",
                unique: true,
                filter: "PreviousEntryId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ContinuityReconciliationEntries_RecordId_Sequence",
                table: "ContinuityReconciliationEntries",
                columns: new[] { "RecordId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContinuityReconciliations_From_To",
                table: "ContinuityReconciliations",
                columns: new[] { "From", "To" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContinuityReconciliationEntries");

            migrationBuilder.DropTable(
                name: "ContinuityReconciliations");
        }
    }
}
