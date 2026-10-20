using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenOrders.Infrastructure.Persistence.Migrations
{
    /// <summary>新增个人微信绑定、独立对话映射及消息去重回执表。</summary>
    public partial class AddPersonalWeixin : Migration
    {
        /// <summary>创建微信接入表及账号、会话和消息唯一索引。</summary>
        /// <param name="migrationBuilder">生成当前数据库建表和索引操作的迁移构造器。</param>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WeixinAccounts",
                columns: table => new
                {
                    UserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    BotId = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    AllowedUserId = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    ProtectedToken = table.Column<string>(type: "TEXT", nullable: false),
                    BaseUrl = table.Column<string>(type: "TEXT", nullable: false),
                    Cursor = table.Column<string>(type: "TEXT", nullable: false),
                    ProviderId = table.Column<int>(type: "INTEGER", nullable: false),
                    SkillId = table.Column<int>(type: "INTEGER", nullable: true),
                    Enabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    Generation = table.Column<Guid>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", nullable: false),
                    LastError = table.Column<string>(type: "TEXT", nullable: true),
                    LastPollUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WeixinAccounts", x => x.UserName);
                });

            migrationBuilder.CreateTable(
                name: "WeixinConversations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    BotId = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    PeerId = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    ConversationId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WeixinConversations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WeixinInboxMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    BotId = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    RemoteMessageId = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Error = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WeixinInboxMessages", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WeixinAccounts_BotId",
                table: "WeixinAccounts",
                column: "BotId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WeixinConversations_UserName_BotId_PeerId",
                table: "WeixinConversations",
                columns: new[] { "UserName", "BotId", "PeerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WeixinInboxMessages_BotId_RemoteMessageId",
                table: "WeixinInboxMessages",
                columns: new[] { "BotId", "RemoteMessageId" },
                unique: true);
        }

        /// <summary>回滚微信接入表，移除本地绑定、会话映射和消息回执。</summary>
        /// <param name="migrationBuilder">生成当前数据库删表操作的迁移构造器。</param>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WeixinAccounts");

            migrationBuilder.DropTable(
                name: "WeixinConversations");

            migrationBuilder.DropTable(
                name: "WeixinInboxMessages");
        }
    }
}
