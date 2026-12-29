using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pipe_Hub.DAL.Entities;

namespace Pipe_Hub.DAL.Configurations;

public sealed class MarketListingConfiguration : IEntityTypeConfiguration<MarketListing>
{
    public void Configure(EntityTypeBuilder<MarketListing> builder)
    {
        builder.ToTable("MarketListings", t =>
        {
            t.HasCheckConstraint("CK_MarketListings_Price", "Price > 0 AND Price <= 1000000000");
            t.HasCheckConstraint("CK_MarketListings_Buyer", "BuyerId IS NULL OR (BuyerId <> SellerId AND ClosedAt IS NOT NULL)");
        });
        builder.Property(l => l.Price).HasPrecision(18, 2);
        builder.Property(l => l.ClosedAt).IsConcurrencyToken();
        builder.HasOne(l => l.Item).WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.Seller).WithMany().HasForeignKey(l => l.SellerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.Buyer).WithMany().HasForeignKey(l => l.BuyerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(l => new { l.SellerId, l.ItemId, l.ClosedAt });
        builder.HasIndex(l => new { l.BuyerId, l.ItemId });
        builder.HasIndex(l => new { l.ItemId, l.ClosedAt, l.Price });
    }
}
