using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenOrders.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTradeOrderRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TradeOrderRecords",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Operation = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Symbol = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Lot = table.Column<double>(type: "REAL", nullable: false),
                    StopLossPrice = table.Column<double>(type: "REAL", nullable: false),
                    PendingPrice = table.Column<double>(type: "REAL", nullable: true),
                    ProfitPoint = table.Column<double>(type: "REAL", nullable: true),
                    Reason = table.Column<string>(type: "TEXT", nullable: false),
                    News = table.Column<string>(type: "TEXT", nullable: false),
                    ChartInterval = table.Column<string>(type: "TEXT", nullable: false),
                    StudiesJson = table.Column<string>(type: "TEXT", nullable: false),
                    EaRequest = table.Column<string>(type: "TEXT", nullable: false),
                    EaResponse = table.Column<string>(type: "TEXT", nullable: false),
                    ScreenshotPath = table.Column<string>(type: "TEXT", nullable: true),
                    ScreenshotUrl = table.Column<string>(type: "TEXT", nullable: true),
                    ReviewNotes = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TradeOrderRecords", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TradeOrderRecords_UserName_CreatedUtc",
                table: "TradeOrderRecords",
                columns: new[] { "UserName", "CreatedUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TradeOrderRecords");
        }
    }
}
