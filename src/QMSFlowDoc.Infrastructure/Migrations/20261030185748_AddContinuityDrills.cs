using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddContinuityDrills : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ContinuityDrillRecords",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    OriginalExecutionDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    OriginalReviewDue = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContinuityDrillRecords", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ContinuityDrillEntries",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    RecordId = table.Column<string>(type: "TEXT", nullable: false),
                    Sequence = table.Column<int>(type: "INTEGER", nullable: false),
                    PreviousEntryId = table.Column<string>(type: "TEXT", nullable: true),
                    TargetEntryId = table.Column<string>(type: "TEXT", nullable: true),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    FormJson = table.Column<string>(type: "TEXT", nullable: false),
                    EvidenceJson = table.Column<string>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RecordedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedByName = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContinuityDrillEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContinuityDrillEntries_ContinuityDrillEntries_PreviousEntryId",
                        column: x => x.PreviousEntryId,
                        principalTable: "ContinuityDrillEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ContinuityDrillEntries_ContinuityDrillRecords_RecordId",
                        column: x => x.RecordId,
                        principalTable: "ContinuityDrillRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContinuityDrillEntries_PreviousEntryId",
                table: "ContinuityDrillEntries",
                column: "PreviousEntryId",
                unique: true,
                filter: "PreviousEntryId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ContinuityDrillEntries_RecordId_Sequence",
                table: "ContinuityDrillEntries",
                columns: new[] { "RecordId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContinuityDrillRecords_Code",
                table: "ContinuityDrillRecords",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContinuityDrillEntries");

            migrationBuilder.DropTable(
                name: "ContinuityDrillRecords");
        }
    }
}
