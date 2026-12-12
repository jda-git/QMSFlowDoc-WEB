using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddContingencyRecovery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ContingencyRecoveryRecords",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    FollowupRecordId = table.Column<string>(type: "TEXT", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContingencyRecoveryRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContingencyRecoveryRecords_ContingencyFollowupRecords_FollowupRecordId",
                        column: x => x.FollowupRecordId,
                        principalTable: "ContingencyFollowupRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ContingencyRecoveryEntries",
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
                    table.PrimaryKey("PK_ContingencyRecoveryEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContingencyRecoveryEntries_ContingencyRecoveryEntries_PreviousEntryId",
                        column: x => x.PreviousEntryId,
                        principalTable: "ContingencyRecoveryEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ContingencyRecoveryEntries_ContingencyRecoveryRecords_RecordId",
                        column: x => x.RecordId,
                        principalTable: "ContingencyRecoveryRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ContingencyRecoveryEntries_PreviousEntryId",
                table: "ContingencyRecoveryEntries",
                column: "PreviousEntryId",
                unique: true,
                filter: "PreviousEntryId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ContingencyRecoveryEntries_RecordId_Sequence",
                table: "ContingencyRecoveryEntries",
                columns: new[] { "RecordId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContingencyRecoveryRecords_FollowupRecordId",
                table: "ContingencyRecoveryRecords",
                column: "FollowupRecordId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContingencyRecoveryEntries");

            migrationBuilder.DropTable(
                name: "ContingencyRecoveryRecords");
        }
    }
}
