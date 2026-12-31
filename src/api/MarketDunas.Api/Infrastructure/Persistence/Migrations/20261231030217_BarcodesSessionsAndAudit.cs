using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketDunas.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BarcodesSessionsAndAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuditEntry",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OccurredAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    Action = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    EntityType = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    EntityId = table.Column<int>(type: "int", nullable: true),
                    EntityLabel = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    Changes = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ParentId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditEntry", x => x.Id);
                    table.CheckConstraint("CK_AuditEntry_Action", "[Action] IN ('creado','modificado','importado')");
                    table.CheckConstraint("CK_AuditEntry_Changes", "ISJSON([Changes]) = 1");
                    table.CheckConstraint("CK_AuditEntry_EntityType", "[EntityType] IN ('producto','importacion','usuario','rol')");
                    table.ForeignKey(
                        name: "FK_AuditEntry_AuditEntry_ParentId",
                        column: x => x.ParentId,
                        principalTable: "AuditEntry",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AuditEntry_User_UserId",
                        column: x => x.UserId,
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProductBarcode",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false, collation: "Modern_Spanish_CI_AS")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductBarcode", x => x.Id);
                    table.CheckConstraint("CK_ProductBarcode_Code", "[Code] <> ''");
                    table.ForeignKey(
                        name: "FK_ProductBarcode_Product_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Product",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserSession",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    EndedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSession", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserSession_User_UserId",
                        column: x => x.UserId,
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovement_OccurredAt",
                table: "StockMovement",
                column: "OccurredAt");

            migrationBuilder.CreateIndex(
                name: "IX_AuditEntry_Entity",
                table: "AuditEntry",
                columns: new[] { "EntityType", "EntityId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEntry_OccurredAt",
                table: "AuditEntry",
                column: "OccurredAt");

            migrationBuilder.CreateIndex(
                name: "IX_AuditEntry_ParentId",
                table: "AuditEntry",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditEntry_UserId",
                table: "AuditEntry",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductBarcode_ProductId",
                table: "ProductBarcode",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "UQ_ProductBarcode_Code",
                table: "ProductBarcode",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserSession_Open",
                table: "UserSession",
                column: "UserId",
                filter: "[EndedAt] IS NULL");

            // Dentro de EXEC para que la migración también sirva como script (un lote por disparador).
            migrationBuilder.Sql("""
            EXEC(N'
            CREATE TRIGGER [TR_AuditEntry_Immutable] ON [AuditEntry] AFTER UPDATE, DELETE AS
            BEGIN
              SET NOCOUNT ON;
              IF EXISTS (SELECT 1 FROM deleted) THROW 51011, ''El historial de cambios no se modifica ni se elimina.'', 1;
            END;
            ');
            """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Con códigos de barras o historial registrados no se revierte: se perderían.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [ProductBarcode]) OR EXISTS (SELECT 1 FROM [AuditEntry]) THROW 51012, 'Hay códigos de barras o historial registrados: no se revierte.', 1;
                """);

            migrationBuilder.DropTable(
                name: "AuditEntry");

            migrationBuilder.DropTable(
                name: "ProductBarcode");

            migrationBuilder.DropTable(
                name: "UserSession");

            migrationBuilder.DropIndex(
                name: "IX_StockMovement_OccurredAt",
                table: "StockMovement");
        }
    }
}
