using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartPantry.Migrations
{
    /// <inheritdoc />
    public partial class AddItemDespensaProductoFkAndUsuarioIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_AppItemsDespensa_ProductoId",
                table: "AppItemsDespensa",
                column: "ProductoId");

            migrationBuilder.CreateIndex(
                name: "IX_AppItemsDespensa_UsuarioId",
                table: "AppItemsDespensa",
                column: "UsuarioId");

            migrationBuilder.Sql(@"
                DELETE i
                FROM [AppItemsDespensa] i
                LEFT JOIN [AppProductos] p ON i.[ProductoId] = p.[Id]
                WHERE p.[Id] IS NULL;
            ");

            migrationBuilder.AddForeignKey(
                name: "FK_AppItemsDespensa_AppProductos_ProductoId",
                table: "AppItemsDespensa",
                column: "ProductoId",
                principalTable: "AppProductos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AppItemsDespensa_AppProductos_ProductoId",
                table: "AppItemsDespensa");

            migrationBuilder.DropIndex(
                name: "IX_AppItemsDespensa_ProductoId",
                table: "AppItemsDespensa");

            migrationBuilder.DropIndex(
                name: "IX_AppItemsDespensa_UsuarioId",
                table: "AppItemsDespensa");
        }
    }
}