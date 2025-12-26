using System;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Inventory_Management.Data.Migrations
{
    public partial class AddLastUpdatedFields : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LastUpdated",
                table: "ASSET",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UpdatedBy",
                table: "ASSET",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastUpdated",
                table: "ASSIGNMENT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UpdatedBy",
                table: "ASSIGNMENT",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "UpdatedBy",
                table: "ASSIGNMENT");

            migrationBuilder.DropColumn(
                name: "LastUpdated",
                table: "ASSIGNMENT");

            migrationBuilder.DropColumn(
                name: "UpdatedBy",
                table: "ASSET");

            migrationBuilder.DropColumn(
                name: "LastUpdated",
                table: "ASSET");
        }
    }
}