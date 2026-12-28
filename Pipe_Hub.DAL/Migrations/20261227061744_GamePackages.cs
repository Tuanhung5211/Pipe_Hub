using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pipe_Hub.DAL.Migrations
{
    /// <inheritdoc />
    public partial class GamePackages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "PackageBytes",
                table: "GameBuilds",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PackageHash",
                table: "GameBuilds",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PackageName",
                table: "GameBuilds",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BuildChunks",
                columns: table => new
                {
                    BuildId = table.Column<int>(type: "int", nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    Data = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BuildChunks", x => new { x.BuildId, x.Sequence });
                    table.ForeignKey(
                        name: "FK_BuildChunks_GameBuilds_BuildId",
                        column: x => x.BuildId,
                        principalTable: "GameBuilds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BuildChunks");

            migrationBuilder.DropColumn(
                name: "PackageBytes",
                table: "GameBuilds");

            migrationBuilder.DropColumn(
                name: "PackageHash",
                table: "GameBuilds");

            migrationBuilder.DropColumn(
                name: "PackageName",
                table: "GameBuilds");
        }
    }
}
