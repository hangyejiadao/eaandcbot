using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenOrders.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAutoTrading : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AutoTradeConfigs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Enabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    Symbol = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    ProviderId = table.Column<int>(type: "INTEGER", nullable: false),
                    ModelName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    SkillId = table.Column<int>(type: "INTEGER", nullable: false),
                    CycleMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    TimeframesJson = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    Lot = table.Column<decimal>(type: "TEXT", nullable: false),
                    StopLossDistance = table.Column<decimal>(type: "TEXT", nullable: false),
                    TakeProfitDistance = table.Column<decimal>(type: "TEXT", nullable: false),
                    ConfidenceThreshold = table.Column<double>(type: "REAL", nullable: false),
                    StrategyIdsJson = table.Column<string>(type: "TEXT", nullable: false),
                    TickerId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    LastRunUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastFinishedUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastExecutionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ConsecutiveFailures = table.Column<int>(type: "INTEGER", nullable: false),
                    AutoPaused = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AutoTradeConfigs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AutoTradeRunLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ConfigId = table.Column<int>(type: "INTEGER", nullable: false),
                    UserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    StartedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    FinishedUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Outcome = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Action = table.Column<string>(type: "TEXT", maxLength: 16, nullable: true),
                    Confidence = table.Column<double>(type: "REAL", nullable: true),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    ContextText = table.Column<string>(type: "TEXT", nullable: false),
                    ModelOutput = table.Column<string>(type: "TEXT", nullable: false),
                    RiskNote = table.Column<string>(type: "TEXT", nullable: false),
                    EaRequest = table.Column<string>(type: "TEXT", nullable: true),
                    EaResponse = table.Column<string>(type: "TEXT", nullable: true),
                    TradeOrderRecordId = table.Column<long>(type: "INTEGER", nullable: true),
                    Error = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AutoTradeRunLogs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AutoTradeConfigs_UserName_Name",
                table: "AutoTradeConfigs",
                columns: new[] { "UserName", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AutoTradeRunLogs_ConfigId_StartedUtc",
                table: "AutoTradeRunLogs",
                columns: new[] { "ConfigId", "StartedUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AutoTradeConfigs");

            migrationBuilder.DropTable(
                name: "AutoTradeRunLogs");
        }
    }
}
