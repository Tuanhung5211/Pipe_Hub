using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pipe_Hub.DAL.Migrations
{
    /// <inheritdoc />
    public partial class PlayerItemMarket : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MarketListings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ItemId = table.Column<int>(type: "int", nullable: false),
                    SellerId = table.Column<int>(type: "int", nullable: false),
                    BuyerId = table.Column<int>(type: "int", nullable: true),
                    Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ClosedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarketListings", x => x.Id);
                    table.CheckConstraint("CK_MarketListings_Buyer", "BuyerId IS NULL OR (BuyerId <> SellerId AND ClosedAt IS NOT NULL)");
                    table.CheckConstraint("CK_MarketListings_Price", "Price > 0 AND Price <= 1000000000");
                    table.ForeignKey(
                        name: "FK_MarketListings_InGameItems_ItemId",
                        column: x => x.ItemId,
                        principalTable: "InGameItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MarketListings_Users_BuyerId",
                        column: x => x.BuyerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MarketListings_Users_SellerId",
                        column: x => x.SellerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MarketListings_BuyerId_ItemId",
                table: "MarketListings",
                columns: new[] { "BuyerId", "ItemId" });

            migrationBuilder.CreateIndex(
                name: "IX_MarketListings_ItemId_ClosedAt_Price",
                table: "MarketListings",
                columns: new[] { "ItemId", "ClosedAt", "Price" });

            migrationBuilder.CreateIndex(
                name: "IX_MarketListings_SellerId_ItemId_ClosedAt",
                table: "MarketListings",
                columns: new[] { "SellerId", "ItemId", "ClosedAt" });

            // Chỉ tạo danh mục sưu tầm cho bản mẫu đi kèm, không tạo lượt mua hay tin bán.
            if (ActiveProvider == "Microsoft.EntityFrameworkCore.SqlServer")
                migrationBuilder.Sql("""
                    INSERT INTO InGameItems (GameId, Name, Description, Price, IsDeleted, CreatedAt)
                    SELECT g.Id, x.Name, N'Vật phẩm sưu tầm trong Pipe Hub, không thay đổi lối chơi.',
                           x.Price, 0, SYSUTCDATETIME()
                    FROM Games g CROSS JOIN (VALUES
                        (N'Ngọc băng', 2500), (N'Huy hiệu săn táo', 5000),
                        (N'Vương miện táo vàng', 7500), (N'Hộp quà rừng xanh', 10000)
                    ) x(Name, Price)
                    WHERE g.Title = N'Rắn săn mồi' AND g.Price = 0 AND g.IsDeleted = 0
                        AND EXISTS (SELECT 1 FROM GameBuilds b WHERE b.GameId = g.Id
                            AND b.PackageName = N'Snake-1.0.0.zip' AND b.ReleasedAt IS NOT NULL)
                        AND NOT EXISTS (SELECT 1 FROM InGameItems i WHERE i.GameId = g.Id);
                    """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MarketListings");
        }
    }
}
