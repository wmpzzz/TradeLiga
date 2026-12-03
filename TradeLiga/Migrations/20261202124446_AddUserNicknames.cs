using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TradeLiga.Migrations
{
    /// <inheritdoc />
    public partial class AddUserNicknames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Nickname",
                table: "AppUsers",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "NormalizedNickname",
                table: "AppUsers",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("""
                WITH names AS (
                    SELECT "Id", 'Player_' || row_number() OVER (ORDER BY "CreatedAtUtc", "Id") AS nick
                    FROM "AppUsers"
                )
                UPDATE "AppUsers" AS u
                SET "Nickname" = names.nick, "NormalizedNickname" = upper(names.nick)
                FROM names WHERE names."Id" = u."Id";

                ALTER TABLE "AppUsers" ALTER COLUMN "Nickname" DROP DEFAULT,
                                       ALTER COLUMN "NormalizedNickname" DROP DEFAULT;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_AppUsers_NormalizedNickname",
                table: "AppUsers",
                column: "NormalizedNickname",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppUsers_NormalizedNickname",
                table: "AppUsers");

            migrationBuilder.DropColumn(
                name: "Nickname",
                table: "AppUsers");

            migrationBuilder.DropColumn(
                name: "NormalizedNickname",
                table: "AppUsers");
        }
    }
}
