using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddControlledCopies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ControlledCopies",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    CopyNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    DocumentId = table.Column<string>(type: "TEXT", nullable: false),
                    DocumentVersionId = table.Column<string>(type: "TEXT", nullable: false),
                    CustodianStaffId = table.Column<string>(type: "TEXT", nullable: false),
                    CustodianUserId = table.Column<string>(type: "TEXT", nullable: false),
                    CustodianName = table.Column<string>(type: "TEXT", nullable: false),
                    RequestedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    RequestedByName = table.Column<string>(type: "TEXT", nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    RequestJson = table.Column<string>(type: "TEXT", nullable: false),
                    SourceSnapshot = table.Column<string>(type: "TEXT", nullable: false),
                    SourceSha256 = table.Column<string>(type: "TEXT", nullable: false),
                    AuthorisedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    AuthorisedByName = table.Column<string>(type: "TEXT", nullable: true),
                    AuthorisationNotes = table.Column<string>(type: "TEXT", nullable: true),
                    GeneratedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    GeneratedByName = table.Column<string>(type: "TEXT", nullable: true),
                    GeneratedPdfSha256 = table.Column<string>(type: "TEXT", nullable: true),
                    PrintedOn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    PlacedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    PlacedByName = table.Column<string>(type: "TEXT", nullable: true),
                    PlacementNotes = table.Column<string>(type: "TEXT", nullable: true),
                    NextReviewOn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EndedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    EndedByName = table.Column<string>(type: "TEXT", nullable: true),
                    EndReason = table.Column<string>(type: "TEXT", nullable: true),
                    WithdrawalEvidenceSnapshot = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ControlledCopies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ControlledCopies_DocumentVersions_DocumentVersionId",
                        column: x => x.DocumentVersionId,
                        principalTable: "DocumentVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ControlledCopies_Documents_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ControlledCopyReviews",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    CopyId = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RecordedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedByName = table.Column<string>(type: "TEXT", nullable: false),
                    DataJson = table.Column<string>(type: "TEXT", nullable: false),
                    SourceStateSnapshot = table.Column<string>(type: "TEXT", nullable: false),
                    Accepted = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ControlledCopyReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ControlledCopyReviews_ControlledCopies_CopyId",
                        column: x => x.CopyId,
                        principalTable: "ControlledCopies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ControlledCopies_CopyNumber",
                table: "ControlledCopies",
                column: "CopyNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ControlledCopies_DocumentId",
                table: "ControlledCopies",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledCopies_DocumentVersionId",
                table: "ControlledCopies",
                column: "DocumentVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ControlledCopyReviews_CopyId",
                table: "ControlledCopyReviews",
                column: "CopyId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ControlledCopyReviews");

            migrationBuilder.DropTable(
                name: "ControlledCopies");
        }
    }
}
