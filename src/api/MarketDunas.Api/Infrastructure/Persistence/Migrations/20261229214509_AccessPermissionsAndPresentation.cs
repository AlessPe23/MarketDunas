using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarketDunas.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AccessPermissionsAndPresentation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Presentation",
                table: "Product",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RolePermission",
                columns: table => new
                {
                    RoleId = table.Column<int>(type: "int", nullable: false),
                    Permission = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermission", x => new { x.RoleId, x.Permission });
                    table.ForeignKey(
                        name: "FK_RolePermission_Role_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Role",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Unidades iniciales para poder registrar productos. Se editan y amplían desde el catálogo; no se pisan las existentes.
            migrationBuilder.Sql("""
                INSERT INTO [UnitOfMeasure] ([Code], [Name], [Symbol], [AllowsFractions])
                SELECT initial.[Code], initial.[Name], initial.[Symbol], initial.[AllowsFractions]
                FROM (VALUES (N'und', N'Unidad', N'und', 0), (N'kg', N'Kilogramo', N'kg', 1), (N'l', N'Litro', N'L', 1),
                    (N'paq', N'Paquete', N'paq', 0), (N'caja', N'Caja', N'caja', 0), (N'doc', N'Docena', N'doc', 0))
                    AS initial ([Code], [Name], [Symbol], [AllowsFractions])
                WHERE NOT EXISTS (SELECT 1 FROM [UnitOfMeasure] AS existing WHERE existing.[Code] = initial.[Code]);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RolePermission");

            migrationBuilder.DropColumn(
                name: "Presentation",
                table: "Product");
        }
    }
}
