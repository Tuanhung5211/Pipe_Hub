using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Pipe_Hub.DAL.Data;

namespace Pipe_Hub.DAL.Migrations;

// Chỉ chuyển các Player đã được cấp quyền trước khi tách vai trò.
// Không suy diễn quyền từ cờ này mỗi lần đăng nhập.
[DbContext(typeof(PipeHubDbContext))]
[Migration("20261228060000_UpgradeLegacyPublishers")]
public sealed class UpgradeLegacyPublishers : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => Move(migrationBuilder, "Player", "Publisher");

    protected override void Down(MigrationBuilder migrationBuilder) => Move(migrationBuilder, "Publisher", "Player");

    private static void Move(MigrationBuilder migrationBuilder, string source, string target) =>
        migrationBuilder.Sql($"""
            UPDATE Users
            SET RoleId = (SELECT Id FROM Roles WHERE Name = '{target}')
            WHERE CanPublish = 1 AND RoleId IN (SELECT Id FROM Roles WHERE Name = '{source}')
              AND EXISTS (SELECT 1 FROM Roles WHERE Name = '{target}');
            """);
}
