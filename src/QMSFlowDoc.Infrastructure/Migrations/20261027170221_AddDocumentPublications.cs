using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDocumentPublications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsCandidate",
                table: "DocumentVersions",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PreparationPublicationId",
                table: "DocumentReadingAssignments",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DocumentPublications",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    RecordNumber = table.Column<string>(type: "TEXT", nullable: false),
                    DocumentId = table.Column<string>(type: "TEXT", nullable: false),
                    BaseVersionId = table.Column<string>(type: "TEXT", nullable: false),
                    CandidateVersionId = table.Column<string>(type: "TEXT", nullable: false),
                    OpenSlot = table.Column<string>(type: "TEXT", nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    BaseFingerprint = table.Column<string>(type: "TEXT", nullable: false),
                    BaseSnapshot = table.Column<string>(type: "TEXT", nullable: false),
                    CandidateSnapshot = table.Column<string>(type: "TEXT", nullable: false),
                    CandidateFingerprint = table.Column<string>(type: "TEXT", nullable: false),
                    Instructions = table.Column<string>(type: "TEXT", nullable: false),
                    RequiredReadersJson = table.Column<string>(type: "TEXT", nullable: false),
                    PlannedEffectiveOn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    NextReviewOn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedByName = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ApprovedByUserId = table.Column<string>(type: "TEXT", nullable: true),
                    ApprovedByName = table.Column<string>(type: "TEXT", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    PublishedByUserId = table.Column<string>(type: "TEXT", nullable: true),
                    PublishedByName = table.Column<string>(type: "TEXT", nullable: true),
                    PublishedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    PublicationEvidence = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentPublications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DocumentPublications_DocumentVersions_BaseVersionId",
                        column: x => x.BaseVersionId,
                        principalTable: "DocumentVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentPublications_DocumentVersions_CandidateVersionId",
                        column: x => x.CandidateVersionId,
                        principalTable: "DocumentVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentPublications_Documents_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DocumentPublicationActions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    PublicationId = table.Column<string>(type: "TEXT", nullable: false),
                    UserId = table.Column<string>(type: "TEXT", nullable: false),
                    UserName = table.Column<string>(type: "TEXT", nullable: false),
                    At = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Action = table.Column<string>(type: "TEXT", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentPublicationActions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DocumentPublicationActions_DocumentPublications_PublicationId",
                        column: x => x.PublicationId,
                        principalTable: "DocumentPublications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentReadingAssignments_PreparationPublicationId",
                table: "DocumentReadingAssignments",
                column: "PreparationPublicationId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentPublicationActions_PublicationId",
                table: "DocumentPublicationActions",
                column: "PublicationId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentPublications_BaseVersionId",
                table: "DocumentPublications",
                column: "BaseVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentPublications_CandidateVersionId",
                table: "DocumentPublications",
                column: "CandidateVersionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentPublications_DocumentId_OpenSlot",
                table: "DocumentPublications",
                columns: new[] { "DocumentId", "OpenSlot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentPublications_RecordNumber",
                table: "DocumentPublications",
                column: "RecordNumber",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_DocumentReadingAssignments_DocumentPublications_PreparationPublicationId",
                table: "DocumentReadingAssignments",
                column: "PreparationPublicationId",
                principalTable: "DocumentPublications",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DocumentReadingAssignments_DocumentPublications_PreparationPublicationId",
                table: "DocumentReadingAssignments");

            migrationBuilder.DropTable(
                name: "DocumentPublicationActions");

            migrationBuilder.DropTable(
                name: "DocumentPublications");

            migrationBuilder.DropIndex(
                name: "IX_DocumentReadingAssignments_PreparationPublicationId",
                table: "DocumentReadingAssignments");

            migrationBuilder.DropColumn(
                name: "IsCandidate",
                table: "DocumentVersions");

            migrationBuilder.DropColumn(
                name: "PreparationPublicationId",
                table: "DocumentReadingAssignments");
        }
    }
}
