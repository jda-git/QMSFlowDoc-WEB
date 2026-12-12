using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDrillEvaluations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ContinuityDrillEvaluations",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    PlanRecordId = table.Column<string>(type: "TEXT", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContinuityDrillEvaluations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContinuityDrillEvaluations_ContinuityDrillRecords_PlanRecordId",
                        column: x => x.PlanRecordId,
                        principalTable: "ContinuityDrillRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ContinuityDrillEvaluationEntries",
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
                    Reason = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RecordedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedByName = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContinuityDrillEvaluationEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContinuityDrillEvaluationEntries_ContinuityDrillEvaluationEntries_PreviousEntryId",
                        column: x => x.PreviousEntryId,
                        principalTable: "ContinuityDrillEvaluationEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ContinuityDrillEvaluationEntries_ContinuityDrillEvaluations_RecordId",
                        column: x => x.RecordId,
                        principalTable: "ContinuityDrillEvaluations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContinuityDrillEvaluationEntries_PreviousEntryId",
                table: "ContinuityDrillEvaluationEntries",
                column: "PreviousEntryId",
                unique: true,
                filter: "PreviousEntryId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ContinuityDrillEvaluationEntries_RecordId_Sequence",
                table: "ContinuityDrillEvaluationEntries",
                columns: new[] { "RecordId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContinuityDrillEvaluations_PlanRecordId",
                table: "ContinuityDrillEvaluations",
                column: "PlanRecordId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContinuityDrillEvaluationEntries");

            migrationBuilder.DropTable(
                name: "ContinuityDrillEvaluations");
        }
    }
}
