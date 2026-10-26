using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenOrders.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UnifyProviderProjectsByUrl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE TEMP TABLE "ProviderUrlMap" AS
                SELECT "Id" AS "OldId",
                       (
                           SELECT MIN(source."Id")
                           FROM "AiConfigurations" AS source
                           WHERE source."Kind" = 'provider'
                             AND source."UserName" = target."UserName"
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
                    FROM "ProviderUrlMap" AS map
                    WHERE map."OldId" = "WeixinAccounts"."ProviderId"
                )
                WHERE "ProviderId" IN (SELECT "OldId" FROM "ProviderUrlMap");
                """);

            migrationBuilder.Sql(
                """
                UPDATE "AiScheduledTasks"
                SET "ProviderId" = (
                    SELECT map."NewId"
                    FROM "ProviderUrlMap" AS map
                    WHERE map."OldId" = "AiScheduledTasks"."ProviderId"
                )
                WHERE "ProviderId" IN (SELECT "OldId" FROM "ProviderUrlMap");
                """);

            migrationBuilder.Sql(
                """
                UPDATE "AiProviderModels"
                SET "AiConfigurationId" = (
                    SELECT map."NewId"
                    FROM "ProviderUrlMap" AS map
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
                            INNER JOIN "ProviderUrlMap" AS map ON map."OldId" = source."Id"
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
                        INNER JOIN "ProviderUrlMap" AS map ON map."OldId" = source."Id"
                        WHERE map."NewId" = "AiConfigurations"."Id" AND source."Enabled" = 1
                    ) THEN 1 ELSE "Enabled" END
                WHERE "Id" IN (SELECT DISTINCT "NewId" FROM "ProviderUrlMap");
                """);

            migrationBuilder.Sql(
                """
                DELETE FROM "AiConfigurations"
                WHERE "Kind" = 'provider'
                  AND "Id" NOT IN (SELECT "NewId" FROM "ProviderUrlMap");
                """);

            migrationBuilder.Sql(
                """
                DROP TABLE "ProviderUrlMap";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_AiConfigurations_UserName_Url",
                table: "AiConfigurations",
                columns: new[] { "UserName", "Url" },
                unique: true,
                filter: "\"Kind\" = 'provider'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AiConfigurations_UserName_Url",
                table: "AiConfigurations");
        }
    }
}
