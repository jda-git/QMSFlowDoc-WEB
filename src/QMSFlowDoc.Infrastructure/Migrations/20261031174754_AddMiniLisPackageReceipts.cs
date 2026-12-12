using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMiniLisPackageReceipts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MiniLisPackageReceipts",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    From = table.Column<DateTime>(type: "TEXT", nullable: false),
                    To = table.Column<DateTime>(type: "TEXT", nullable: false),
                    SourceGeneratedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ParserVersion = table.Column<string>(type: "TEXT", nullable: false),
                    PackageFingerprint = table.Column<string>(type: "TEXT", nullable: false),
                    PackageJson = table.Column<string>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RecordedByUserId = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedByName = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MiniLisPackageReceipts", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MiniLisPackageReceipts_From_To",
                table: "MiniLisPackageReceipts",
                columns: new[] { "From", "To" });

            migrationBuilder.CreateIndex(
                name: "IX_MiniLisPackageReceipts_PackageFingerprint_ParserVersion",
                table: "MiniLisPackageReceipts",
                columns: new[] { "PackageFingerprint", "ParserVersion" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MiniLisPackageReceipts");
        }
    }
}
