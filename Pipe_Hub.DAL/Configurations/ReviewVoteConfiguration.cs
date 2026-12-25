using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pipe_Hub.DAL.Entities;

namespace Pipe_Hub.DAL.Configurations;

public class ReviewVoteConfiguration : IEntityTypeConfiguration<ReviewVote>
{
    public void Configure(EntityTypeBuilder<ReviewVote> builder)
    {
        builder.ToTable("ReviewVotes");

        builder.HasKey(v => v.Id);

        builder.Property(v => v.VoteType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(v => v.GuestToken)
            .HasMaxLength(200);

        builder.HasIndex(v => v.ReviewId);
        builder.HasIndex(v => v.UserId);

        // Review → Vote (Cascade — vote thuộc review)
        builder.HasOne(v => v.Review)
            .WithMany()
            .HasForeignKey(v => v.ReviewId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
