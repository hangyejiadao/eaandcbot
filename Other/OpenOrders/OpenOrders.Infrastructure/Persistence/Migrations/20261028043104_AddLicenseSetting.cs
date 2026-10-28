using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OpenOrders.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLicenseSetting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LicenseSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ProtectedLicenseKey = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: false),
                    ApplicationName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    AppKey = table.Column<string>(type: "TEXT", maxLength: 128, nullable: true),
                    StartDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ExpireDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastVerifiedUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    LastVerifySucceeded = table.Column<bool>(type: "INTEGER", nullable: false),
                    LastVerifyMessage = table.Column<string>(type: "TEXT", maxLength: 512, nullable: true),
                    UpdatedBy = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LicenseSettings", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LicenseSettings");
        }
    }
}
