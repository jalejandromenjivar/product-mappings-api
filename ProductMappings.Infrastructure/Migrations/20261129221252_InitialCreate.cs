using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ProductMappings.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PosProducts",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Price = table.Column<decimal>(type: "TEXT", precision: 10, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PosProducts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProductMappings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    StoreId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Provider = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    ExternalItemId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    PosProductId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductMappings", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "PosProducts",
                columns: new[] { "Id", "IsActive", "Name", "Price" },
                values: new object[,]
                {
                    { "P-100", true, "Hamburguesa clásica", 6.50m },
                    { "P-101", true, "Papas medianas", 2.75m },
                    { "P-102", true, "Refresco mediano", 1.95m },
                    { "P-103", true, "Combo familiar", 18.00m },
                    { "P-104", false, "Ensalada de temporada", 5.25m }
                });

            migrationBuilder.InsertData(
                table: "ProductMappings",
                columns: new[] { "Id", "CreatedAtUtc", "ExternalItemId", "PosProductId", "Provider", "StoreId" },
                values: new object[] { 1, new DateTime(2026, 11, 25, 15, 4, 5, 0, DateTimeKind.Utc), "UE-OLD-9", "P-104", "UberEats", "STORE-1" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductMappings_StoreId_Provider_ExternalItemId",
                table: "ProductMappings",
                columns: new[] { "StoreId", "Provider", "ExternalItemId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PosProducts");

            migrationBuilder.DropTable(
                name: "ProductMappings");
        }
    }
}
