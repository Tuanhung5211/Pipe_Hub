using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pipe_Hub.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddUserCanPublish : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CanPublish",
                table: "Users",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CanPublish",
                table: "Users");
        }
    }
}
