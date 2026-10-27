using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenOrders.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAiModelMultimodalCheckedUtc : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "MultimodalCheckedUtc",
                table: "AiProviderModels",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MultimodalCheckedUtc",
                table: "AiProviderModels");
        }
    }
}
