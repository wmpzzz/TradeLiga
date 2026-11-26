using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TradeLiga.Migrations
{
    /// <inheritdoc />
    public partial class AddDemoPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "PaidAmount",
                table: "Orders",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PurchaseToken",
                table: "Orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DemoBalance",
                table: "AppUsers",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 1000m);

            migrationBuilder.CreateIndex(
                name: "IX_Orders_BuyerId_PurchaseToken",
                table: "Orders",
                columns: new[] { "BuyerId", "PurchaseToken" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_AppUsers_DemoBalance",
                table: "AppUsers",
                sql: "\"DemoBalance\" >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Orders_BuyerId_PurchaseToken",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AppUsers_DemoBalance",
                table: "AppUsers");

            migrationBuilder.DropColumn(
                name: "PaidAmount",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PurchaseToken",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DemoBalance",
                table: "AppUsers");
        }
    }
}
