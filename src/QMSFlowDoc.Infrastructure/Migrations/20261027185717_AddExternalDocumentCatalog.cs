using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddExternalDocumentCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ExternalDocumentCatalogs",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    CatalogCode = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    IdentityKey = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedByName = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExternalDocumentCatalogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ExternalDocumentEditions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    CatalogId = table.Column<string>(type: "TEXT", nullable: false),
                    RecordNumber = table.Column<string>(type: "TEXT", nullable: false),
                    EditionKey = table.Column<string>(type: "TEXT", nullable: false),
                    Slot = table.Column<string>(type: "TEXT", nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    DefinitionJson = table.Column<string>(type: "TEXT", nullable: false),
                    DefinitionHash = table.Column<string>(type: "TEXT", nullable: false),
                    NextReviewOn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedByName = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    AdoptedByUserId = table.Column<string>(type: "TEXT", nullable: true),
                    AdoptedByName = table.Column<string>(type: "TEXT", nullable: true),
                    AdoptedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    AdoptionNotes = table.Column<string>(type: "TEXT", nullable: true),
                    EndedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    EndedByName = table.Column<string>(type: "TEXT", nullable: true),
                    EndReason = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExternalDocumentEditions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExternalDocumentEditions_ExternalDocumentCatalogs_CatalogId",
                        column: x => x.CatalogId,
                        principalTable: "ExternalDocumentCatalogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExternalDocumentReviews",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    EditionId = table.Column<string>(type: "TEXT", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    RecordNumber = table.Column<string>(type: "TEXT", nullable: false),
                    FormJson = table.Column<string>(type: "TEXT", nullable: false),
                    EditionSnapshot = table.Column<string>(type: "TEXT", nullable: false),
                    ConfirmedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ConfirmedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    ConfirmedByName = table.Column<string>(type: "TEXT", nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ResolvedByName = table.Column<string>(type: "TEXT", nullable: true),
                    ResolutionEvidenceJson = table.Column<string>(type: "TEXT", nullable: true),
                    ResolutionNotes = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExternalDocumentReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExternalDocumentReviews_ExternalDocumentEditions_EditionId",
                        column: x => x.EditionId,
                        principalTable: "ExternalDocumentEditions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExternalDocumentCatalogs_CatalogCode",
                table: "ExternalDocumentCatalogs",
                column: "CatalogCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExternalDocumentCatalogs_IdentityKey",
                table: "ExternalDocumentCatalogs",
                column: "IdentityKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExternalDocumentEditions_CatalogId_EditionKey",
                table: "ExternalDocumentEditions",
                columns: new[] { "CatalogId", "EditionKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExternalDocumentEditions_CatalogId_Slot",
                table: "ExternalDocumentEditions",
                columns: new[] { "CatalogId", "Slot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExternalDocumentEditions_RecordNumber",
                table: "ExternalDocumentEditions",
                column: "RecordNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExternalDocumentReviews_EditionId",
                table: "ExternalDocumentReviews",
                column: "EditionId");

            migrationBuilder.CreateIndex(
                name: "IX_ExternalDocumentReviews_RecordNumber",
                table: "ExternalDocumentReviews",
                column: "RecordNumber",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TEMP TABLE "__QmsExternalCatalogDownGuard" (RecordCount INTEGER CONSTRAINT External_catalog_history_cannot_be_discarded CHECK (RecordCount = 0));
                INSERT INTO "__QmsExternalCatalogDownGuard" SELECT COUNT(*) FROM "ExternalDocumentCatalogs";
                INSERT INTO "__QmsExternalCatalogDownGuard" SELECT COUNT(*) FROM "ExternalDocumentEditions";
                INSERT INTO "__QmsExternalCatalogDownGuard" SELECT COUNT(*) FROM "ExternalDocumentReviews";
                DROP TABLE "__QmsExternalCatalogDownGuard";
                """);
            migrationBuilder.DropTable(
                name: "ExternalDocumentReviews");

            migrationBuilder.DropTable(
                name: "ExternalDocumentEditions");

            migrationBuilder.DropTable(
                name: "ExternalDocumentCatalogs");
        }
    }
}
