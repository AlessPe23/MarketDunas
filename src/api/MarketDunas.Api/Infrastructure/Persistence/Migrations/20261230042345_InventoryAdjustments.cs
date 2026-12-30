using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketDunas.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InventoryAdjustments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Un producto con entradas y sin carga inicial quedaría bloqueado: antes hay que definir su punto de partida.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [StockMovement]) OR EXISTS (SELECT 1 FROM [StockBalance])
                    THROW 51000, 'Ya hay existencias o movimientos: se debe definir su carga inicial antes de aplicar esta migración.', 1;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovement_Source",
                table: "StockMovement");

            migrationBuilder.AddColumn<long>(
                name: "CorrectsMovementId",
                table: "StockMovement",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "StockAdjustmentLineId",
                table: "StockMovement",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "UQ_StockMovement_Id_Product",
                table: "StockMovement",
                columns: new[] { "Id", "ProductId" });

            migrationBuilder.CreateTable(
                name: "StockAdjustment",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Reason = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    DocumentReference = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RequestedByUserId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    DecidedByUserId = table.Column<int>(type: "int", nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    DecisionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ExecutedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    ClientRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockAdjustment", x => x.Id);
                    table.CheckConstraint("CK_StockAdjustment_Dates", "([RequestedAt] IS NULL OR [RequestedAt] >= [CreatedAt]) AND ([DecidedAt] IS NULL OR [DecidedAt] >= [RequestedAt]) AND ([ExecutedAt] IS NULL OR [ExecutedAt] >= [DecidedAt])");
                    table.CheckConstraint("CK_StockAdjustment_InitialDocument", "[Reason] <> 'carga_inicial' OR ([DocumentReference] IS NOT NULL AND LEN(LTRIM([DocumentReference])) > 0)");
                    table.CheckConstraint("CK_StockAdjustment_LossNotes", "[Reason] NOT IN ('merma','deterioro') OR ([Notes] IS NOT NULL AND LEN(LTRIM([Notes])) > 0)");
                    table.CheckConstraint("CK_StockAdjustment_Reason", "[Reason] IN ('carga_inicial','diferencia_conteo','merma','deterioro','error_registro')");
                    table.CheckConstraint("CK_StockAdjustment_Separation", "[DecidedByUserId] IS NULL OR [DecidedByUserId] <> [RequestedByUserId]");
                    table.CheckConstraint("CK_StockAdjustment_Status", "([Status] IN ('borrador','descartada') AND [RequestedAt] IS NULL AND [DecidedByUserId] IS NULL AND [DecidedAt] IS NULL AND [DecisionNote] IS NULL AND [ExecutedAt] IS NULL)\nOR ([Status] = 'pendiente' AND [RequestedAt] IS NOT NULL AND [DecidedByUserId] IS NULL AND [DecidedAt] IS NULL AND [DecisionNote] IS NULL AND [ExecutedAt] IS NULL)\nOR ([Status] = 'rechazada' AND [RequestedAt] IS NOT NULL AND [DecidedByUserId] IS NOT NULL AND [DecidedAt] IS NOT NULL AND [DecisionNote] IS NOT NULL AND LEN(LTRIM([DecisionNote])) > 0 AND [ExecutedAt] IS NULL)\nOR ([Status] = 'ejecutada' AND [RequestedAt] IS NOT NULL AND [DecidedByUserId] IS NOT NULL AND [DecidedAt] IS NOT NULL AND [ExecutedAt] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_StockAdjustment_DecidedBy",
                        column: x => x.DecidedByUserId,
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockAdjustment_RequestedBy",
                        column: x => x.RequestedByUserId,
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockAdjustmentLine",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockAdjustmentId = table.Column<long>(type: "bigint", nullable: false),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    UnitCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RegisteredQuantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    CorrectedQuantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    Difference = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false, computedColumnSql: "CONVERT(decimal(18,3), [CorrectedQuantity] - ISNULL([RegisteredQuantity], 0))", stored: true),
                    ObservedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    RecordedAt = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    LastMovementId = table.Column<long>(type: "bigint", nullable: true),
                    CorrectedMovementId = table.Column<long>(type: "bigint", nullable: true),
                    CorrectMovementQuantity = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockAdjustmentLine", x => x.Id);
                    table.UniqueConstraint("UQ_StockAdjustmentLine_Id_Product", x => new { x.Id, x.ProductId });
                    table.CheckConstraint("CK_StockAdjustmentLine_Correction", "([CorrectedMovementId] IS NULL AND [CorrectMovementQuantity] IS NULL) OR ([CorrectedMovementId] IS NOT NULL AND [CorrectMovementQuantity] IS NOT NULL)");
                    table.CheckConstraint("CK_StockAdjustmentLine_Observed", "[ObservedAt] <= [RecordedAt]");
                    table.CheckConstraint("CK_StockAdjustmentLine_Quantity", "[CorrectedQuantity] >= 0 AND ([RegisteredQuantity] IS NULL OR [RegisteredQuantity] >= 0)");
                    table.ForeignKey(
                        name: "FK_StockAdjustmentLine_Adjustment",
                        column: x => x.StockAdjustmentId,
                        principalTable: "StockAdjustment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockAdjustmentLine_CorrectedMovement",
                        columns: x => new { x.CorrectedMovementId, x.ProductId },
                        principalTable: "StockMovement",
                        principalColumns: new[] { "Id", "ProductId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockAdjustmentLine_LastMovement",
                        columns: x => new { x.LastMovementId, x.ProductId },
                        principalTable: "StockMovement",
                        principalColumns: new[] { "Id", "ProductId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockAdjustmentLine_Product",
                        column: x => x.ProductId,
                        principalTable: "Product",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockAdjustmentLine_Unit",
                        column: x => x.UnitCode,
                        principalTable: "UnitOfMeasure",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovement_CorrectsMovementId_ProductId",
                table: "StockMovement",
                columns: new[] { "CorrectsMovementId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovement_StockAdjustmentLineId_ProductId",
                table: "StockMovement",
                columns: new[] { "StockAdjustmentLineId", "ProductId" },
                unique: true,
                filter: "[StockAdjustmentLineId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_StockMovement_AdjustmentLine",
                table: "StockMovement",
                column: "StockAdjustmentLineId",
                unique: true,
                filter: "[StockAdjustmentLineId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_StockMovement_Corrects",
                table: "StockMovement",
                column: "CorrectsMovementId",
                unique: true,
                filter: "[CorrectsMovementId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_StockMovement_InitialLoad",
                table: "StockMovement",
                column: "ProductId",
                unique: true,
                filter: "[Type] = 'carga_inicial'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovement_Source",
                table: "StockMovement",
                sql: "([Type] = 'recepcion' AND [GoodsReceiptLineId] IS NOT NULL AND [StockAdjustmentLineId] IS NULL AND [CorrectsMovementId] IS NULL AND [Quantity] > 0)\nOR ([Type] = 'carga_inicial' AND [GoodsReceiptLineId] IS NULL AND [StockAdjustmentLineId] IS NOT NULL AND [CorrectsMovementId] IS NULL AND [Quantity] >= 0 AND [BalanceAfter] = [Quantity])\nOR ([Type] = 'ajuste' AND [GoodsReceiptLineId] IS NULL AND [StockAdjustmentLineId] IS NOT NULL AND [Quantity] <> 0)");

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustment_DecidedByUserId",
                table: "StockAdjustment",
                column: "DecidedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustment_RequestedByUserId",
                table: "StockAdjustment",
                column: "RequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustment_Status",
                table: "StockAdjustment",
                columns: new[] { "Status", "RequestedAt" });

            migrationBuilder.CreateIndex(
                name: "UQ_StockAdjustment_ClientRequest",
                table: "StockAdjustment",
                column: "ClientRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustmentLine_CorrectedMovementId_ProductId",
                table: "StockAdjustmentLine",
                columns: new[] { "CorrectedMovementId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustmentLine_LastMovementId_ProductId",
                table: "StockAdjustmentLine",
                columns: new[] { "LastMovementId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustmentLine_Product",
                table: "StockAdjustmentLine",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustmentLine_UnitCode",
                table: "StockAdjustmentLine",
                column: "UnitCode");

            migrationBuilder.CreateIndex(
                name: "UQ_StockAdjustmentLine_Adjustment_Product",
                table: "StockAdjustmentLine",
                columns: new[] { "StockAdjustmentId", "ProductId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovement_AdjustmentLine",
                table: "StockMovement",
                columns: new[] { "StockAdjustmentLineId", "ProductId" },
                principalTable: "StockAdjustmentLine",
                principalColumns: new[] { "Id", "ProductId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovement_Corrects",
                table: "StockMovement",
                columns: new[] { "CorrectsMovementId", "ProductId" },
                principalTable: "StockMovement",
                principalColumns: new[] { "Id", "ProductId" },
                onDelete: ReferentialAction.Restrict);

            // Los disparadores van dentro de EXEC para que la migración también sirva como script (un lote por disparador).
            // Historial inalterable, también desde SQL Server.
            migrationBuilder.Sql("""
            EXEC(N'
            CREATE TRIGGER [TR_StockMovement_Immutable] ON [StockMovement] AFTER UPDATE, DELETE AS
            BEGIN
              SET NOCOUNT ON;
              IF EXISTS (SELECT 1 FROM deleted) THROW 51001, ''Los movimientos de inventario no se modifican ni se eliminan.'', 1;
            END;
            ');
            """);

            // Todo movimiento coincide con la existencia y, si nace de una solicitud, con lo autorizado y con quien lo autorizó.
            migrationBuilder.Sql("""
            EXEC(N'
            CREATE TRIGGER [TR_StockMovement_Origin] ON [StockMovement] AFTER INSERT AS
            BEGIN
              SET NOCOUNT ON;
              IF EXISTS (SELECT 1 FROM inserted i LEFT JOIN [StockBalance] b ON b.[ProductId] = i.[ProductId] WHERE b.[ProductId] IS NULL OR b.[Quantity] <> i.[BalanceAfter])
                THROW 51004, ''El movimiento no coincide con la existencia del producto.'', 1;
              IF EXISTS (SELECT 1 FROM inserted i WHERE i.[Type] <> ''carga_inicial''
                  AND NOT EXISTS (SELECT 1 FROM [StockMovement] m WHERE m.[ProductId] = i.[ProductId] AND m.[Type] = ''carga_inicial'' AND m.[Id] < i.[Id]))
                THROW 51005, ''El producto está «Sin dato»: primero necesita su carga inicial.'', 1;
              IF EXISTS (SELECT 1 FROM inserted i WHERE i.[Type] = ''carga_inicial''
                  AND EXISTS (SELECT 1 FROM [StockMovement] m WHERE m.[ProductId] = i.[ProductId] AND m.[Id] <> i.[Id]))
                THROW 51006, ''El producto ya tiene movimientos: no admite carga inicial.'', 1;
              IF EXISTS (
                SELECT 1 FROM inserted i
                JOIN [StockAdjustmentLine] l ON l.[Id] = i.[StockAdjustmentLineId]
                JOIN [StockAdjustment] a ON a.[Id] = l.[StockAdjustmentId]
                WHERE a.[Status] <> ''ejecutada'' OR a.[DecidedByUserId] <> i.[UserId] OR a.[ExecutedAt] <> i.[OccurredAt] OR l.[Difference] <> i.[Quantity]
                   OR i.[Type] <> CASE WHEN a.[Reason] = ''carga_inicial'' THEN ''carga_inicial'' ELSE ''ajuste'' END
                   OR ISNULL(i.[CorrectsMovementId], 0) <> ISNULL(l.[CorrectedMovementId], 0))
                THROW 51007, ''El movimiento no corresponde a una solicitud autorizada.'', 1;
            END;
            ');
            """);

            // Flujo de la solicitud. Al presentarla se comprueba que sus líneas correspondan al motivo.
            migrationBuilder.Sql("""
            EXEC(N'
            CREATE TRIGGER [TR_StockAdjustment_Flow] ON [StockAdjustment] AFTER INSERT, UPDATE, DELETE AS
            BEGIN
              SET NOCOUNT ON;
              IF EXISTS (SELECT 1 FROM inserted i LEFT JOIN deleted d ON d.[Id] = i.[Id] WHERE d.[Id] IS NULL AND i.[Status] <> ''borrador'')
                THROW 51002, ''Toda solicitud empieza como borrador.'', 1;
              IF EXISTS (
                SELECT 1 FROM deleted d LEFT JOIN inserted i ON i.[Id] = d.[Id]
                WHERE i.[Id] IS NULL OR i.[RequestedByUserId] <> d.[RequestedByUserId] OR i.[Reason] <> d.[Reason]
                   OR i.[CreatedAt] <> d.[CreatedAt] OR i.[ClientRequestId] <> d.[ClientRequestId]
                   OR d.[Status] IN (''ejecutada'',''rechazada'',''descartada'')
                   OR (d.[Status] = ''borrador'' AND i.[Status] NOT IN (''borrador'',''pendiente'',''descartada''))
                   OR (d.[Status] = ''pendiente'' AND (i.[Status] NOT IN (''ejecutada'',''rechazada'')
                       OR EXISTS (SELECT i.[RequestedAt], i.[DocumentReference], i.[Notes] EXCEPT SELECT d.[RequestedAt], d.[DocumentReference], d.[Notes]))))
                THROW 51002, ''Cambio no permitido en la solicitud de inventario.'', 1;
              IF EXISTS (
                SELECT 1 FROM inserted i JOIN deleted d ON d.[Id] = i.[Id]
                WHERE d.[Status] = ''borrador'' AND i.[Status] = ''pendiente''
                  AND (NOT EXISTS (SELECT 1 FROM [StockAdjustmentLine] l WHERE l.[StockAdjustmentId] = i.[Id])
                    OR EXISTS (
                      SELECT 1 FROM [StockAdjustmentLine] l LEFT JOIN [StockMovement] o ON o.[Id] = l.[CorrectedMovementId]
                      WHERE l.[StockAdjustmentId] = i.[Id] AND (
                           (i.[Reason] = ''carga_inicial'' AND (l.[RegisteredQuantity] IS NOT NULL OR l.[LastMovementId] IS NOT NULL))
                        OR (i.[Reason] <> ''carga_inicial'' AND (l.[RegisteredQuantity] IS NULL OR l.[LastMovementId] IS NULL))
                        OR (i.[Reason] IN (''merma'',''deterioro'') AND l.[Difference] >= 0)
                        OR (i.[Reason] <> ''error_registro'' AND l.[CorrectedMovementId] IS NOT NULL)
                        OR (i.[Reason] = ''error_registro'' AND (o.[Id] IS NULL OR l.[Difference] = 0
                            OR l.[Difference] <> l.[CorrectMovementQuantity] - o.[Quantity]
                            OR (o.[Quantity] >= 0 AND l.[CorrectMovementQuantity] < 0)
                            OR (o.[Quantity] < 0 AND l.[CorrectMovementQuantity] > 0)))))))
                THROW 51008, ''Las líneas no corresponden al motivo de la solicitud.'', 1;
            END;
            ');
            """);

            // Solo un borrador admite cambios en sus líneas. El candado impide agregar una mientras otra sesión lo presenta.
            migrationBuilder.Sql("""
            EXEC(N'
            CREATE TRIGGER [TR_StockAdjustmentLine_Frozen] ON [StockAdjustmentLine] AFTER INSERT, UPDATE, DELETE AS
            BEGIN
              SET NOCOUNT ON;
              IF EXISTS (
                SELECT 1 FROM [StockAdjustment] a WITH (UPDLOCK, HOLDLOCK)
                WHERE a.[Id] IN (SELECT [StockAdjustmentId] FROM inserted UNION SELECT [StockAdjustmentId] FROM deleted) AND a.[Status] <> ''borrador'')
                THROW 51003, ''La solicitud ya fue presentada: sus líneas no cambian.'', 1;
            END;
            ');
            """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Con solicitudes registradas no se revierte: se perdería el historial.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [StockAdjustment]) THROW 51010, 'Hay solicitudes registradas: no se revierte.', 1;
                DROP TRIGGER [TR_StockAdjustmentLine_Frozen], [TR_StockAdjustment_Flow], [TR_StockMovement_Origin], [TR_StockMovement_Immutable];
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_StockMovement_AdjustmentLine",
                table: "StockMovement");

            migrationBuilder.DropForeignKey(
                name: "FK_StockMovement_Corrects",
                table: "StockMovement");

            migrationBuilder.DropTable(
                name: "StockAdjustmentLine");

            migrationBuilder.DropTable(
                name: "StockAdjustment");

            migrationBuilder.DropUniqueConstraint(
                name: "UQ_StockMovement_Id_Product",
                table: "StockMovement");

            migrationBuilder.DropIndex(
                name: "IX_StockMovement_CorrectsMovementId_ProductId",
                table: "StockMovement");

            migrationBuilder.DropIndex(
                name: "IX_StockMovement_StockAdjustmentLineId_ProductId",
                table: "StockMovement");

            migrationBuilder.DropIndex(
                name: "UX_StockMovement_AdjustmentLine",
                table: "StockMovement");

            migrationBuilder.DropIndex(
                name: "UX_StockMovement_Corrects",
                table: "StockMovement");

            migrationBuilder.DropIndex(
                name: "UX_StockMovement_InitialLoad",
                table: "StockMovement");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovement_Source",
                table: "StockMovement");

            migrationBuilder.DropColumn(
                name: "CorrectsMovementId",
                table: "StockMovement");

            migrationBuilder.DropColumn(
                name: "StockAdjustmentLineId",
                table: "StockMovement");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovement_Source",
                table: "StockMovement",
                sql: "[Type] = 'recepcion' AND [GoodsReceiptLineId] IS NOT NULL AND [Quantity] > 0");
        }
    }
}
