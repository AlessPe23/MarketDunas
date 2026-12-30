using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketDunas.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PurchaseSuggestions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SuggestionRequest",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RequestedByUserId = table.Column<int>(type: "int", nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    ForecastRunId = table.Column<int>(type: "int", nullable: true),
                    ClientRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SuggestionRequest", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SuggestionRequest_ForecastRun_ForecastRunId",
                        column: x => x.ForecastRunId,
                        principalTable: "ForecastRun",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SuggestionRequest_User_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseSuggestion",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SuggestionRequestId = table.Column<long>(type: "bigint", nullable: false),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    DemandForecastId = table.Column<long>(type: "bigint", nullable: true),
                    StockAtCalculation = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    LeadTimeDays = table.Column<int>(type: "int", nullable: true),
                    SuggestedQuantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    UnavailableReason = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseSuggestion", x => x.Id);
                    table.CheckConstraint("CK_PurchaseSuggestion_Result", "([SuggestedQuantity] IS NOT NULL AND [SuggestedQuantity] >= 0 AND [UnavailableReason] IS NULL) OR ([SuggestedQuantity] IS NULL AND [UnavailableReason] IS NOT NULL)");
                    table.CheckConstraint("CK_PurchaseSuggestion_Stock", "[StockAtCalculation] >= 0");
                    table.ForeignKey(
                        name: "FK_PurchaseSuggestion_DemandForecast",
                        columns: x => new { x.DemandForecastId, x.ProductId },
                        principalTable: "DemandForecast",
                        principalColumns: new[] { "Id", "ProductId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseSuggestion_Product_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Product",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseSuggestion_SuggestionRequest_SuggestionRequestId",
                        column: x => x.SuggestionRequestId,
                        principalTable: "SuggestionRequest",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SuggestionDecision",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PurchaseSuggestionId = table.Column<long>(type: "bigint", nullable: false),
                    Decision = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    FinalQuantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DecidedByUserId = table.Column<int>(type: "int", nullable: false),
                    DecidedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SuggestionDecision", x => x.Id);
                    table.CheckConstraint("CK_SuggestionDecision_Quantity", "([Decision] IN ('aceptada', 'modificada') AND [FinalQuantity] IS NOT NULL AND [FinalQuantity] > 0) OR ([Decision] = 'rechazada' AND [FinalQuantity] IS NULL)");
                    table.ForeignKey(
                        name: "FK_SuggestionDecision_PurchaseSuggestion_PurchaseSuggestionId",
                        column: x => x.PurchaseSuggestionId,
                        principalTable: "PurchaseSuggestion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SuggestionDecision_User_DecidedByUserId",
                        column: x => x.DecidedByUserId,
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseSuggestion_DemandForecastId_ProductId",
                table: "PurchaseSuggestion",
                columns: new[] { "DemandForecastId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseSuggestion_ProductId",
                table: "PurchaseSuggestion",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "UQ_PurchaseSuggestion_Request_Product",
                table: "PurchaseSuggestion",
                columns: new[] { "SuggestionRequestId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SuggestionDecision_DecidedByUserId",
                table: "SuggestionDecision",
                column: "DecidedByUserId");

            migrationBuilder.CreateIndex(
                name: "UQ_SuggestionDecision_Suggestion",
                table: "SuggestionDecision",
                column: "PurchaseSuggestionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SuggestionRequest_ForecastRunId",
                table: "SuggestionRequest",
                column: "ForecastRunId");

            migrationBuilder.CreateIndex(
                name: "IX_SuggestionRequest_RequestedByUserId",
                table: "SuggestionRequest",
                column: "RequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "UQ_SuggestionRequest_ClientRequest",
                table: "SuggestionRequest",
                column: "ClientRequestId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SuggestionDecision");

            migrationBuilder.DropTable(
                name: "PurchaseSuggestion");

            migrationBuilder.DropTable(
                name: "SuggestionRequest");
        }
    }
}
