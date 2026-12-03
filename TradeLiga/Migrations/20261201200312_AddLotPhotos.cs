using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TradeLiga.Migrations
{
    /// <inheritdoc />
    public partial class AddLotPhotos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PhotoCount",
                table: "Lots",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "LotPhotos",
                columns: table => new
                {
                    LotId = table.Column<int>(type: "integer", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    Picture = table.Column<byte[]>(type: "bytea", nullable: false),
                    Thumbnail = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LotPhotos", x => new { x.LotId, x.Position });
                    table.ForeignKey(
                        name: "FK_LotPhotos_Lots_LotId",
                        column: x => x.LotId,
                        principalTable: "Lots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LotPhotos");

            migrationBuilder.DropColumn(
                name: "PhotoCount",
                table: "Lots");
        }
    }
}
