using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenOrders.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AllowMultipleProvidersPerUrl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AiConfigurations_UserName",
                table: "AiConfigurations");

            migrationBuilder.DropIndex(
                name: "IX_AiConfigurations_UserName_Url",
                table: "AiConfigurations");

            migrationBuilder.CreateIndex(
                name: "IX_AiConfigurations_UserName",
                table: "AiConfigurations",
                column: "UserName",
                filter: "\"Kind\" = 'provider' AND \"Enabled\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_AiConfigurations_UserName_Url",
                table: "AiConfigurations",
                columns: new[] { "UserName", "Url" },
                filter: "\"Kind\" = 'provider'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AiConfigurations_UserName",
                table: "AiConfigurations");

            migrationBuilder.DropIndex(
                name: "IX_AiConfigurations_UserName_Url",
                table: "AiConfigurations");

            migrationBuilder.CreateIndex(
                name: "IX_AiConfigurations_UserName",
                table: "AiConfigurations",
                column: "UserName",
                unique: true,
                filter: "\"Kind\" = 'provider' AND \"Enabled\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_AiConfigurations_UserName_Url",
                table: "AiConfigurations",
                columns: new[] { "UserName", "Url" },
                unique: true,
                filter: "\"Kind\" = 'provider'");
        }
    }
}
