using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenOrders.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddScheduledWeixinDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ProtectedContextToken",
                table: "WeixinConversations",
                type: "TEXT",
                maxLength: 16384,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Delivery",
                table: "AiScheduledTasks",
                type: "TEXT",
                maxLength: 32,
                nullable: false,
                defaultValue: "conversation");

            migrationBuilder.AddColumn<string>(
                name: "WeixinBotId",
                table: "AiScheduledTasks",
                type: "TEXT",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WeixinPeerId",
                table: "AiScheduledTasks",
                type: "TEXT",
                maxLength: 256,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProtectedContextToken",
                table: "WeixinConversations");

            migrationBuilder.DropColumn(
                name: "Delivery",
                table: "AiScheduledTasks");

            migrationBuilder.DropColumn(
                name: "WeixinBotId",
                table: "AiScheduledTasks");

            migrationBuilder.DropColumn(
                name: "WeixinPeerId",
                table: "AiScheduledTasks");
        }
    }
}
