using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDocumentReviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DocumentReviewRecords",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    RecordNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    DocumentId = table.Column<string>(type: "TEXT", nullable: false),
                    DocumentVersionId = table.Column<string>(type: "TEXT", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    OpenSlot = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    FormJson = table.Column<string>(type: "TEXT", nullable: false),
                    SourceFingerprint = table.Column<string>(type: "TEXT", nullable: false),
                    SourceSnapshot = table.Column<string>(type: "TEXT", nullable: false),
                    PreviousReviewDue = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedByName = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    TechnicalReviewerUserId = table.Column<string>(type: "TEXT", nullable: true),
                    TechnicalReviewerName = table.Column<string>(type: "TEXT", nullable: true),
                    TechnicalReviewedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    QualityReviewerUserId = table.Column<string>(type: "TEXT", nullable: true),
                    QualityReviewerName = table.Column<string>(type: "TEXT", nullable: true),
                    QualityReviewedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CompletedByUserId = table.Column<string>(type: "TEXT", nullable: true),
                    CompletedByName = table.Column<string>(type: "TEXT", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CompletionNotes = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentReviewRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DocumentReviewRecords_DocumentVersions_DocumentVersionId",
                        column: x => x.DocumentVersionId,
                        principalTable: "DocumentVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentReviewRecords_Documents_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DocumentReviewActions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    RecordId = table.Column<string>(type: "TEXT", nullable: false),
                    Action = table.Column<string>(type: "TEXT", nullable: false),
                    UserId = table.Column<string>(type: "TEXT", nullable: false),
                    UserName = table.Column<string>(type: "TEXT", nullable: false),
                    At = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: false),
                    FormSnapshot = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentReviewActions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DocumentReviewActions_DocumentReviewRecords_RecordId",
                        column: x => x.RecordId,
                        principalTable: "DocumentReviewRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentReviewActions_RecordId",
                table: "DocumentReviewActions",
                column: "RecordId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentReviewRecords_DocumentId",
                table: "DocumentReviewRecords",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentReviewRecords_DocumentVersionId_OpenSlot",
                table: "DocumentReviewRecords",
                columns: new[] { "DocumentVersionId", "OpenSlot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentReviewRecords_RecordNumber",
                table: "DocumentReviewRecords",
                column: "RecordNumber",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentReviewActions");

            migrationBuilder.DropTable(
                name: "DocumentReviewRecords");
        }
    }
}
