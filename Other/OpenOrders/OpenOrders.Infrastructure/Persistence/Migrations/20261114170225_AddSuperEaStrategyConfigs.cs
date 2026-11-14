using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenOrders.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSuperEaStrategyConfigs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SuperEaStrategyConfigs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    Symbol = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    StopLossPoint = table.Column<int>(type: "INTEGER", nullable: false),
                    ProfitPoint = table.Column<int>(type: "INTEGER", nullable: false),
                    PositionIsFixedPosition = table.Column<bool>(type: "INTEGER", nullable: false),
                    PositionIsPercentage = table.Column<bool>(type: "INTEGER", nullable: false),
                    PositionFixedValue = table.Column<double>(type: "REAL", nullable: false),
                    PositionPercentageValue = table.Column<int>(type: "INTEGER", nullable: false),
                    AddAgainstTrendIsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    AddAgainstTrendInterval = table.Column<int>(type: "INTEGER", nullable: false),
                    AddAgainstTrendMaxCount = table.Column<int>(type: "INTEGER", nullable: false),
                    AddAgainstTrendStartPoint = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SuperEaStrategyConfigs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SuperEaStrategyEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ConfigId = table.Column<int>(type: "INTEGER", nullable: false),
                    StrategyId = table.Column<long>(type: "INTEGER", nullable: false),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    StrategyName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    CloseReverseOrder = table.Column<bool>(type: "INTEGER", nullable: false),
                    OrderType = table.Column<int>(type: "INTEGER", nullable: false),
                    IsCloseBuy = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsCloseSell = table.Column<bool>(type: "INTEGER", nullable: false),
                    TradeFrequency = table.Column<int>(type: "INTEGER", nullable: false),
                    CreateTime = table.Column<DateTime>(type: "TEXT", nullable: false),
                    PositionIsFixedPosition = table.Column<bool>(type: "INTEGER", nullable: false),
                    PositionIsPercentage = table.Column<bool>(type: "INTEGER", nullable: false),
                    PositionFixedValue = table.Column<double>(type: "REAL", nullable: false),
                    PositionPercentageValue = table.Column<int>(type: "INTEGER", nullable: false),
                    AddAgainstTrendIsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                    AddAgainstTrendInterval = table.Column<int>(type: "INTEGER", nullable: false),
                    AddAgainstTrendMaxCount = table.Column<int>(type: "INTEGER", nullable: false),
                    AddAgainstTrendStartPoint = table.Column<int>(type: "INTEGER", nullable: false),
                    RsiBreakJson = table.Column<string>(type: "TEXT", nullable: false),
                    MaArrangeJson = table.Column<string>(type: "TEXT", nullable: false),
                    MaCrossJson = table.Column<string>(type: "TEXT", nullable: false),
                    MacdZeroJson = table.Column<string>(type: "TEXT", nullable: false),
                    MacdCrossJson = table.Column<string>(type: "TEXT", nullable: false),
                    LineJson = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SuperEaStrategyEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SuperEaStrategyEntries_SuperEaStrategyConfigs_ConfigId",
                        column: x => x.ConfigId,
                        principalTable: "SuperEaStrategyConfigs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SuperEaStrategyConfigs_UserName_Symbol",
                table: "SuperEaStrategyConfigs",
                columns: new[] { "UserName", "Symbol" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SuperEaStrategyEntries_ConfigId_SortOrder",
                table: "SuperEaStrategyEntries",
                columns: new[] { "ConfigId", "SortOrder" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SuperEaStrategyEntries");

            migrationBuilder.DropTable(
                name: "SuperEaStrategyConfigs");
        }
    }
}
