using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketDunas.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ForecastStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ForecastRun",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ModelName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ModelVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DataFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    DataTo = table.Column<DateOnly>(type: "date", nullable: false),
                    GeneratedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForecastRun", x => x.Id);
                    table.CheckConstraint("CK_ForecastRun_Data", "[DataTo] >= [DataFrom]");
                    table.CheckConstraint("CK_ForecastRun_Status", "[Status] IN ('completada', 'fallida')");
                });

            migrationBuilder.CreateTable(
                name: "DemandForecast",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ForecastRunId = table.Column<int>(type: "int", nullable: false),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    PeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                    PeriodEnd = table.Column<DateOnly>(type: "date", nullable: false),
                    PredictedQuantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DemandForecast", x => x.Id);
                    table.UniqueConstraint("UQ_DemandForecast_Id_Product", x => new { x.Id, x.ProductId });
                    table.CheckConstraint("CK_DemandForecast_Period", "[PeriodEnd] >= [PeriodStart]");
                    table.CheckConstraint("CK_DemandForecast_Quantity", "[PredictedQuantity] >= 0");
                    table.ForeignKey(
                        name: "FK_DemandForecast_ForecastRun_ForecastRunId",
                        column: x => x.ForecastRunId,
                        principalTable: "ForecastRun",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DemandForecast_Product_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Product",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ForecastMetric",
                columns: table => new
                {
                    ForecastRunId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Value = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ForecastMetric", x => new { x.ForecastRunId, x.Name });
                    table.ForeignKey(
                        name: "FK_ForecastMetric_ForecastRun_ForecastRunId",
                        column: x => x.ForecastRunId,
                        principalTable: "ForecastRun",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DemandForecast_ProductId",
                table: "DemandForecast",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "UQ_DemandForecast_Run_Product_Start",
                table: "DemandForecast",
                columns: new[] { "ForecastRunId", "ProductId", "PeriodStart" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DemandForecast");

            migrationBuilder.DropTable(
                name: "ForecastMetric");

            migrationBuilder.DropTable(
                name: "ForecastRun");
        }
    }
}
