using AbobaRadio.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AbobaRadio.Data.Configurations;

internal sealed class SkipVoteConfiguration : IEntityTypeConfiguration<SkipVote>
{
    public void Configure(EntityTypeBuilder<SkipVote> builder)
    {
        builder.HasKey(v => new { v.PlayId, v.MemberId });

        builder.HasOne(v => v.Play)
            .WithMany(p => p.SkipVotes)
            .HasForeignKey(v => v.PlayId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(v => v.Member)
            .WithMany()
            .HasForeignKey(v => v.MemberId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
