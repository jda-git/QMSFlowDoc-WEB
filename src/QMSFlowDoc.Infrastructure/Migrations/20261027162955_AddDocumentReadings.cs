using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDocumentReadings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DocumentReadingAssignments",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    RecordNumber = table.Column<string>(type: "TEXT", nullable: false),
                    DocumentId = table.Column<string>(type: "TEXT", nullable: false),
                    DocumentVersionId = table.Column<string>(type: "TEXT", nullable: false),
                    StaffProfileId = table.Column<string>(type: "TEXT", nullable: false),
                    ReaderUserId = table.Column<string>(type: "TEXT", nullable: false),
                    ReaderName = table.Column<string>(type: "TEXT", nullable: false),
                    ReaderPosition = table.Column<string>(type: "TEXT", nullable: false),
                    SourceLabel = table.Column<string>(type: "TEXT", nullable: false),
                    SourceSnapshot = table.Column<string>(type: "TEXT", nullable: false),
                    SourceFingerprint = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    AssignedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    AssignedByName = table.Column<string>(type: "TEXT", nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DueOn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Instructions = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    OpenSlot = table.Column<string>(type: "TEXT", nullable: true),
                    AcknowledgedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Acknowledgement = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentReadingAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DocumentReadingAssignments_DocumentVersions_DocumentVersionId",
                        column: x => x.DocumentVersionId,
                        principalTable: "DocumentVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentReadingAssignments_Documents_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentReadingAssignments_StaffProfiles_StaffProfileId",
                        column: x => x.StaffProfileId,
                        principalTable: "StaffProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DocumentReadingActions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    AssignmentId = table.Column<string>(type: "TEXT", nullable: false),
                    UserId = table.Column<string>(type: "TEXT", nullable: false),
                    UserName = table.Column<string>(type: "TEXT", nullable: false),
                    At = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Action = table.Column<string>(type: "TEXT", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentReadingActions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DocumentReadingActions_DocumentReadingAssignments_AssignmentId",
                        column: x => x.AssignmentId,
                        principalTable: "DocumentReadingAssignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentReadingActions_AssignmentId",
                table: "DocumentReadingActions",
                column: "AssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentReadingAssignments_DocumentId",
                table: "DocumentReadingAssignments",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentReadingAssignments_DocumentVersionId_ReaderUserId_OpenSlot",
                table: "DocumentReadingAssignments",
                columns: new[] { "DocumentVersionId", "ReaderUserId", "OpenSlot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentReadingAssignments_RecordNumber",
                table: "DocumentReadingAssignments",
                column: "RecordNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentReadingAssignments_StaffProfileId",
                table: "DocumentReadingAssignments",
                column: "StaffProfileId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentReadingActions");

            migrationBuilder.DropTable(
                name: "DocumentReadingAssignments");
        }
    }
}
