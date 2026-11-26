using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TradeLiga.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppUsers",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    PasswordHash = table.Column<string>(type: "text", nullable: false),
                    Roles = table.Column<int>(type: "integer", nullable: false),
                    EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    IsBlocked = table.Column<bool>(type: "boolean", nullable: false),
                    FailedLoginCount = table.Column<int>(type: "integer", nullable: false),
                    LockoutUntilUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppUsers", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppUsers_NormalizedEmail",
                table: "AppUsers",
                column: "NormalizedEmail",
                unique: true);

            migrationBuilder.Sql("""
                INSERT INTO "AppUsers"
                    ("Id", "Email", "NormalizedEmail", "PasswordHash", "Roles",
                     "EmailConfirmed", "IsBlocked", "FailedLoginCount", "LockoutUntilUtc", "CreatedAtUtc")
                SELECT u."Id",
                       COALESCE(u."Email", u."UserName"),
                       COALESCE(u."NormalizedEmail", upper(COALESCE(u."Email", u."UserName"))),
                       COALESCE(u."PasswordHash", ''),
                       COALESCE((SELECT bit_or(CASE r."Name"
                           WHEN 'Buyer' THEN 1 WHEN 'Seller' THEN 2
                           WHEN 'Moderator' THEN 4 WHEN 'Administrator' THEN 8
                           ELSE 0 END)
                           FROM "AspNetUserRoles" ur
                           JOIN "AspNetRoles" r ON r."Id" = ur."RoleId"
                           WHERE ur."UserId" = u."Id"), 1),
                       u."EmailConfirmed", false, 0, NULL, now()
                FROM "AspNetUsers" u
                WHERE COALESCE(u."Email", u."UserName") IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppUsers");

        }
    }
}
