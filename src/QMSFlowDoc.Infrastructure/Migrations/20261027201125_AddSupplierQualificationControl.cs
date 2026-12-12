using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSupplierQualificationControl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SupplierQualificationScopes",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    SupplierId = table.Column<string>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    CurrentAssessmentId = table.Column<string>(type: "TEXT", nullable: true),
                    Suspended = table.Column<bool>(type: "INTEGER", nullable: false),
                    SuspensionReason = table.Column<string>(type: "TEXT", nullable: false),
                    SuspendedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    SuspendedByName = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierQualificationScopes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierQualificationScopes_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupplierQualifications",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    ScopeId = table.Column<string>(type: "TEXT", nullable: false),
                    Version = table.Column<int>(type: "INTEGER", nullable: false),
                    Slot = table.Column<string>(type: "TEXT", nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    RevisionToken = table.Column<string>(type: "TEXT", nullable: false),
                    DataJson = table.Column<string>(type: "TEXT", nullable: false),
                    DefinitionHash = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedByName = table.Column<string>(type: "TEXT", nullable: false),
                    ConfirmedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ConfirmedByUserId = table.Column<string>(type: "TEXT", nullable: true),
                    ConfirmedByName = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierQualifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierQualifications_SupplierQualificationScopes_ScopeId",
                        column: x => x.ScopeId,
                        principalTable: "SupplierQualificationScopes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupplierQualificationActions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    ScopeId = table.Column<string>(type: "TEXT", nullable: false),
                    AssessmentId = table.Column<string>(type: "TEXT", nullable: true),
                    Kind = table.Column<string>(type: "TEXT", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: false),
                    Snapshot = table.Column<string>(type: "TEXT", nullable: true),
                    UserId = table.Column<string>(type: "TEXT", nullable: false),
                    UserName = table.Column<string>(type: "TEXT", nullable: false),
                    At = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierQualificationActions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierQualificationActions_SupplierQualificationScopes_ScopeId",
                        column: x => x.ScopeId,
                        principalTable: "SupplierQualificationScopes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierQualificationActions_SupplierQualifications_AssessmentId",
                        column: x => x.AssessmentId,
                        principalTable: "SupplierQualifications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualificationActions_AssessmentId",
                table: "SupplierQualificationActions",
                column: "AssessmentId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualificationActions_ScopeId",
                table: "SupplierQualificationActions",
                column: "ScopeId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualifications_ScopeId_Slot",
                table: "SupplierQualifications",
                columns: new[] { "ScopeId", "Slot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualifications_ScopeId_Version",
                table: "SupplierQualifications",
                columns: new[] { "ScopeId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierQualificationScopes_SupplierId_Code",
                table: "SupplierQualificationScopes",
                columns: new[] { "SupplierId", "Code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE TEMP TABLE __QmsSupplierDownGuard (Count INTEGER CHECK (Count = 0)); INSERT INTO __QmsSupplierDownGuard SELECT (SELECT COUNT(*) FROM SupplierQualificationScopes) + (SELECT COUNT(*) FROM SupplierQualifications) + (SELECT COUNT(*) FROM SupplierQualificationActions); DROP TABLE __QmsSupplierDownGuard;");
            migrationBuilder.DropTable(
                name: "SupplierQualificationActions");

            migrationBuilder.DropTable(
                name: "SupplierQualifications");

            migrationBuilder.DropTable(
                name: "SupplierQualificationScopes");
        }
    }
}
