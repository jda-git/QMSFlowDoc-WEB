using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddServiceCalendars : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ServiceCalendarRecords",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceCalendarRecords", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ServiceCalendarEntries",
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
                    table.PrimaryKey("PK_ServiceCalendarEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ServiceCalendarEntries_ServiceCalendarEntries_PreviousEntryId",
                        column: x => x.PreviousEntryId,
                        principalTable: "ServiceCalendarEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ServiceCalendarEntries_ServiceCalendarRecords_RecordId",
                        column: x => x.RecordId,
                        principalTable: "ServiceCalendarRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceCalendarEntries_PreviousEntryId",
                table: "ServiceCalendarEntries",
                column: "PreviousEntryId",
                unique: true,
                filter: "PreviousEntryId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceCalendarEntries_RecordId_Sequence",
                table: "ServiceCalendarEntries",
                columns: new[] { "RecordId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceCalendarRecords_Code",
                table: "ServiceCalendarRecords",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ServiceCalendarEntries");

            migrationBuilder.DropTable(
                name: "ServiceCalendarRecords");
        }
    }
}
