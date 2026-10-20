using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenOrders.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// 为订单记录增加按周期保存的截图集合。
    /// </summary>
    public partial class AddChartScreenshotSets : Migration
    {
        /// <summary>
        /// 添加截图本地路径和公开地址 JSON 字段。
        /// </summary>
        /// <param name="migrationBuilder">数据库迁移构建器。</param>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ChartScreenshotPathsJson",
                table: "TradeOrderRecords",
                type: "TEXT",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "ChartScreenshotUrlsJson",
                table: "TradeOrderRecords",
                type: "TEXT",
                nullable: false,
                defaultValue: "{}");
        }

        /// <summary>
        /// 删除截图本地路径和公开地址 JSON 字段。
        /// </summary>
        /// <param name="migrationBuilder">数据库迁移构建器。</param>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ChartScreenshotPathsJson",
                table: "TradeOrderRecords");

            migrationBuilder.DropColumn(
                name: "ChartScreenshotUrlsJson",
                table: "TradeOrderRecords");
        }
    }
}
