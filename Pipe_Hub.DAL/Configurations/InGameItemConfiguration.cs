using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pipe_Hub.DAL.Entities;

namespace Pipe_Hub.DAL.Configurations;

public class InGameItemConfiguration : IEntityTypeConfiguration<InGameItem>
{
    public void Configure(EntityTypeBuilder<InGameItem> builder)
    {
        builder.ToTable("InGameItems");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(120);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.Price).HasPrecision(18, 2);
        builder.HasOne(x => x.Game).WithMany().HasForeignKey(x => x.GameId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.GameId);
    }
}

public class InGameItemSaleConfiguration : IEntityTypeConfiguration<InGameItemSale>
{
    public void Configure(EntityTypeBuilder<InGameItemSale> builder)
    {
        builder.ToTable("InGameItemSales");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Quantity).HasDefaultValue(1);
        builder.Property(x => x.UnitPrice).HasPrecision(18, 2);
        builder.HasOne(x => x.Item).WithMany(i => i.Sales).HasForeignKey(x => x.InGameItemId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Buyer).WithMany().HasForeignKey(x => x.BuyerUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.SoldAt);
    }
}
