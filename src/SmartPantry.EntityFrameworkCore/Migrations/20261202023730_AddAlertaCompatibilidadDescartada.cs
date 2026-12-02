using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartPantry.Migrations
{
    /// <inheritdoc />
    public partial class AddAlertaCompatibilidadDescartada : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeleterId",
                table: "AppAlertasCompatibilidadDescartadas");

            migrationBuilder.DropColumn(
                name: "DeletionTime",
                table: "AppAlertasCompatibilidadDescartadas");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "AppAlertasCompatibilidadDescartadas");

            migrationBuilder.DropColumn(
                name: "LastModificationTime",
                table: "AppAlertasCompatibilidadDescartadas");

            migrationBuilder.DropColumn(
                name: "LastModifierId",
                table: "AppAlertasCompatibilidadDescartadas");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DeleterId",
                table: "AppAlertasCompatibilidadDescartadas",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletionTime",
                table: "AppAlertasCompatibilidadDescartadas",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "AppAlertasCompatibilidadDescartadas",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastModificationTime",
                table: "AppAlertasCompatibilidadDescartadas",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LastModifierId",
                table: "AppAlertasCompatibilidadDescartadas",
                type: "uniqueidentifier",
                nullable: true);
        }
    }
}
