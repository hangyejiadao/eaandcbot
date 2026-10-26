using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenOrders.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAiProviderModels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AiProviderModels",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AiConfigurationId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiProviderModels", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AiProviderModels_AiConfigurations_AiConfigurationId",
                        column: x => x.AiConfigurationId,
                        principalTable: "AiConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql(
                """
                INSERT INTO "AiProviderModels" ("AiConfigurationId", "Name")
                SELECT "Id", TRIM("Model")
                FROM "AiConfigurations"
                WHERE "Kind" = 'provider' AND LENGTH(TRIM("Model")) > 0;
                """);

            migrationBuilder.Sql(
                """
                CREATE TEMP TABLE "ProviderProjectMap" AS
                SELECT "Id" AS "OldId",
                       (
                           SELECT MIN(source."Id")
                           FROM "AiConfigurations" AS source
                           WHERE source."Kind" = 'provider'
                             AND source."UserName" = target."UserName"
                             AND source."Name" = target."Name"
                             AND source."Url" = target."Url"
                       ) AS "NewId"
                FROM "AiConfigurations" AS target
                WHERE target."Kind" = 'provider';
                """);

            migrationBuilder.Sql(
                """
                UPDATE "WeixinAccounts"
                SET "ProviderId" = (
                    SELECT map."NewId"
                    FROM "ProviderProjectMap" AS map
                    WHERE map."OldId" = "WeixinAccounts"."ProviderId"
                )
                WHERE "ProviderId" IN (SELECT "OldId" FROM "ProviderProjectMap");
                """);

            migrationBuilder.Sql(
                """
                UPDATE "AiScheduledTasks"
                SET "ProviderId" = (
                    SELECT map."NewId"
                    FROM "ProviderProjectMap" AS map
                    WHERE map."OldId" = "AiScheduledTasks"."ProviderId"
                )
                WHERE "ProviderId" IN (SELECT "OldId" FROM "ProviderProjectMap");
                """);

            migrationBuilder.Sql(
                """
                UPDATE "AiProviderModels"
                SET "AiConfigurationId" = (
                    SELECT map."NewId"
                    FROM "ProviderProjectMap" AS map
                    WHERE map."OldId" = "AiProviderModels"."AiConfigurationId"
                );
                """);

            migrationBuilder.Sql(
                """
                DELETE FROM "AiProviderModels"
                WHERE "Id" NOT IN (
                    SELECT MIN("Id")
                    FROM "AiProviderModels"
                    GROUP BY "AiConfigurationId", "Name"
                );
                """);

            migrationBuilder.Sql(
                """
                UPDATE "AiConfigurations"
                SET "Model" = COALESCE(
                        (
                            SELECT source."Model"
                            FROM "AiConfigurations" AS source
                            INNER JOIN "ProviderProjectMap" AS map ON map."OldId" = source."Id"
                            WHERE map."NewId" = "AiConfigurations"."Id"
                              AND source."Enabled" = 1
                              AND LENGTH(TRIM(source."Model")) > 0
                            ORDER BY source."Id"
                            LIMIT 1
                        ),
                        "Model"
                    ),
                    "Enabled" = CASE WHEN EXISTS (
                        SELECT 1
                        FROM "AiConfigurations" AS source
                        INNER JOIN "ProviderProjectMap" AS map ON map."OldId" = source."Id"
                        WHERE map."NewId" = "AiConfigurations"."Id" AND source."Enabled" = 1
                    ) THEN 1 ELSE "Enabled" END
                WHERE "Id" IN (SELECT DISTINCT "NewId" FROM "ProviderProjectMap");
                """);

            migrationBuilder.Sql(
                """
                DELETE FROM "AiConfigurations"
                WHERE "Kind" = 'provider'
                  AND "Id" NOT IN (SELECT "NewId" FROM "ProviderProjectMap");
                """);

            migrationBuilder.Sql(
                """
                DROP TABLE "ProviderProjectMap";
                """);

            migrationBuilder.Sql(
                """
                UPDATE "AiConfigurations"
                SET "Enabled" = 0
                WHERE "Kind" = 'provider'
                  AND "Enabled" = 1
                  AND "Id" NOT IN (
                      SELECT MIN("Id")
                      FROM "AiConfigurations"
                      WHERE "Kind" = 'provider' AND "Enabled" = 1
                      GROUP BY "UserName"
                  );
                """);

            migrationBuilder.CreateIndex(
                name: "IX_AiConfigurations_UserName",
                table: "AiConfigurations",
                column: "UserName",
                unique: true,
                filter: "\"Kind\" = 'provider' AND \"Enabled\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_AiProviderModels_AiConfigurationId_Name",
                table: "AiProviderModels",
                columns: new[] { "AiConfigurationId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiProviderModels");

            migrationBuilder.DropIndex(
                name: "IX_AiConfigurations_UserName",
                table: "AiConfigurations");
        }
    }
}
