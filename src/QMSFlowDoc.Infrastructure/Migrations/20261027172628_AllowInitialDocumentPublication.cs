using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QMSFlowDoc.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AllowInitialDocumentPublication : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "BaseVersionId",
                table: "DocumentPublications",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "TEXT");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Never invent a predecessor when reverting a database containing initial publications.
            migrationBuilder.Sql("""
                CREATE TEMP TABLE "__QmsInitialPublicationDownGuard" (
                    InitialCount INTEGER CONSTRAINT No_initial_publications_can_be_downgraded CHECK (InitialCount = 0)
                );
                INSERT INTO "__QmsInitialPublicationDownGuard"
                    SELECT COUNT(*) FROM "DocumentPublications" WHERE "BaseVersionId" IS NULL;
                DROP TABLE "__QmsInitialPublicationDownGuard";
                """);
            migrationBuilder.AlterColumn<string>(
                name: "BaseVersionId",
                table: "DocumentPublications",
                type: "TEXT",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldNullable: true);
        }
    }
}
