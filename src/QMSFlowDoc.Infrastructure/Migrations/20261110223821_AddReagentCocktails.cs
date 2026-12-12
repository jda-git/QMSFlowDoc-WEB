using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddReagentCocktails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CocktailRecipes",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Version = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    DefinitionJson = table.Column<string>(type: "TEXT", nullable: false),
                    DefinitionHash = table.Column<string>(type: "TEXT", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedByName = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ApprovedByUserId = table.Column<string>(type: "TEXT", nullable: true),
                    ApprovedByName = table.Column<string>(type: "TEXT", nullable: true),
                    ApprovedUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CocktailRecipes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CocktailBatches",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    RecipeId = table.Column<string>(type: "TEXT", nullable: false),
                    LotNumber = table.Column<string>(type: "TEXT", maxLength: 48, nullable: false),
                    RecipeCode = table.Column<string>(type: "TEXT", nullable: false),
                    RecipeVersion = table.Column<int>(type: "INTEGER", nullable: false),
                    RecipeSnapshot = table.Column<string>(type: "TEXT", nullable: false),
                    PreparationHash = table.Column<string>(type: "TEXT", nullable: false),
                    PreparedOn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ExpiresOn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RequestedTests = table.Column<int>(type: "INTEGER", nullable: false),
                    ExcessPercent = table.Column<decimal>(type: "TEXT", nullable: false),
                    DosePerTestUl = table.Column<decimal>(type: "TEXT", nullable: false),
                    TotalVolumeUl = table.Column<decimal>(type: "TEXT", nullable: false),
                    RemainingVolumeUl = table.Column<decimal>(type: "TEXT", nullable: false),
                    TheoreticalTests = table.Column<int>(type: "INTEGER", nullable: false),
                    Location = table.Column<string>(type: "TEXT", nullable: false),
                    PreparationNotes = table.Column<string>(type: "TEXT", nullable: false),
                    PreparedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    PreparedByName = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CocktailBatches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CocktailBatches_CocktailRecipes_RecipeId",
                        column: x => x.RecipeId,
                        principalTable: "CocktailRecipes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CocktailBatchComponents",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    BatchId = table.Column<string>(type: "TEXT", nullable: false),
                    ReagentId = table.Column<string>(type: "TEXT", nullable: false),
                    ReagentLotId = table.Column<string>(type: "TEXT", nullable: false),
                    ReagentName = table.Column<string>(type: "TEXT", nullable: false),
                    Fluorescence = table.Column<string>(type: "TEXT", nullable: false),
                    Clone = table.Column<string>(type: "TEXT", nullable: false),
                    SourceLotNumber = table.Column<string>(type: "TEXT", nullable: false),
                    SourceExpiryOn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    SourceOpenedOn = table.Column<DateTime>(type: "TEXT", nullable: true),
                    EffectiveExpiryOn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    VolumeUl = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CocktailBatchComponents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CocktailBatchComponents_CocktailBatches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "CocktailBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CocktailBatchComponents_ReagentLots_ReagentLotId",
                        column: x => x.ReagentLotId,
                        principalTable: "ReagentLots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CocktailBatchEvents",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    BatchId = table.Column<string>(type: "TEXT", nullable: false),
                    Kind = table.Column<string>(type: "TEXT", nullable: false),
                    Sequence = table.Column<int>(type: "INTEGER", nullable: false),
                    OutcomeStatus = table.Column<int>(type: "INTEGER", nullable: false),
                    RemainingVolumeUl = table.Column<decimal>(type: "TEXT", nullable: false),
                    ContentHash = table.Column<string>(type: "TEXT", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: false),
                    UserId = table.Column<string>(type: "TEXT", nullable: false),
                    UserName = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    VolumeUl = table.Column<decimal>(type: "TEXT", nullable: false),
                    EvidenceVersionId = table.Column<string>(type: "TEXT", nullable: true),
                    EvidenceSnapshot = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CocktailBatchEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CocktailBatchEvents_CocktailBatches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "CocktailBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CocktailBatchComponents_BatchId_ReagentId",
                table: "CocktailBatchComponents",
                columns: new[] { "BatchId", "ReagentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CocktailBatchComponents_ReagentLotId",
                table: "CocktailBatchComponents",
                column: "ReagentLotId");

            migrationBuilder.CreateIndex(
                name: "IX_CocktailBatches_LotNumber",
                table: "CocktailBatches",
                column: "LotNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CocktailBatches_RecipeId",
                table: "CocktailBatches",
                column: "RecipeId");

            migrationBuilder.CreateIndex(
                name: "IX_CocktailBatchEvents_BatchId_Sequence",
                table: "CocktailBatchEvents",
                columns: new[] { "BatchId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CocktailRecipes_Code_Version",
                table: "CocktailRecipes",
                columns: new[] { "Code", "Version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE TEMP TABLE __QmsCocktailsDownGuard (Count INTEGER CHECK (Count = 0)); INSERT INTO __QmsCocktailsDownGuard SELECT (SELECT COUNT(*) FROM CocktailRecipes) + (SELECT COUNT(*) FROM CocktailBatches) + (SELECT COUNT(*) FROM CocktailBatchComponents) + (SELECT COUNT(*) FROM CocktailBatchEvents); DROP TABLE __QmsCocktailsDownGuard;");
            migrationBuilder.DropTable(
                name: "CocktailBatchComponents");

            migrationBuilder.DropTable(
                name: "CocktailBatchEvents");

            migrationBuilder.DropTable(
                name: "CocktailBatches");

            migrationBuilder.DropTable(
                name: "CocktailRecipes");
        }
    }
}
