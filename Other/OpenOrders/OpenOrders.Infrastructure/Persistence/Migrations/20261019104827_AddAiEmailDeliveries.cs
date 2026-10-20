using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenOrders.Infrastructure.Persistence.Migrations
{
    /// <summary>增加邮件投递回执，使用唯一摘要阻止同轮重复发送。</summary>
    public partial class AddAiEmailDeliveries : Migration
    {
        /// <summary>创建不包含授权码或邮件正文的邮件回执表及唯一索引。</summary>
        /// <param name="migrationBuilder">SQLite 数据库迁移构建器。</param>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AiEmailDeliveries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    DeduplicationKey = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    ConfigurationId = table.Column<int>(type: "INTEGER", nullable: false),
                    ToAddress = table.Column<string>(type: "TEXT", maxLength: 320, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Message = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiEmailDeliveries", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AiEmailDeliveries_UserName_DeduplicationKey",
                table: "AiEmailDeliveries",
                columns: new[] { "UserName", "DeduplicationKey" },
                unique: true);
        }

        /// <summary>回退邮件回执表，不改变既有 AI 配置。</summary>
        /// <param name="migrationBuilder">SQLite 数据库迁移构建器。</param>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiEmailDeliveries");
        }
    }
}
