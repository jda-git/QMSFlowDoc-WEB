using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAuthenticatedAuditSequence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuditChainLinks",
                columns: table => new
                {
                    AuditLogId = table.Column<string>(type: "TEXT", nullable: false),
                    Sequence = table.Column<long>(type: "INTEGER", nullable: false),
                    FormatVersion = table.Column<int>(type: "INTEGER", nullable: false),
                    EventIntegrityVersion = table.Column<int>(type: "INTEGER", nullable: false),
                    EventHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    EventDigest = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    PreviousEventHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    PreviousLinkHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    LinkHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    RecoveryId = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditChainLinks", x => x.AuditLogId);
                    table.ForeignKey(
                        name: "FK_AuditChainLinks_AuditLogs_AuditLogId",
                        column: x => x.AuditLogId,
                        principalTable: "AuditLogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditChainLinks_Sequence",
                table: "AuditChainLinks",
                column: "Sequence",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditChainLinks");
        }
    }
}
