using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pipe_Hub.DAL.Migrations
{
    /// <inheritdoc />
    public partial class UserArchiveAndOrderPayment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "Users",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentMethod",
                table: "Orders",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            // Trước khi có cột PaymentMethod, CheckoutAsync ghi tiền ví vào ghi chú.
            migrationBuilder.Sql("UPDATE Orders SET PaymentMethod = 'vietqr' WHERE Status = 0 AND Note LIKE N'VietQR — đã dùng ví 0đ,%'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PaymentMethod",
                table: "Orders");
        }
    }
}
