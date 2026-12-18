using AbobaRadio.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AbobaRadio.Data.Configurations;

internal sealed class ListenSessionConfiguration : IEntityTypeConfiguration<ListenSession>
{
    public void Configure(EntityTypeBuilder<ListenSession> builder)
    {
        builder.Property(s => s.IcecastClientId).HasMaxLength(64);

        // Icecast ids restart with Icecast, so they are not unique over time.
        builder.HasIndex(s => s.IcecastClientId);
        builder.HasIndex(s => new { s.MemberId, s.StartedAt });

        builder.HasOne(s => s.Member)
            .WithMany()
            .HasForeignKey(s => s.MemberId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(s => s.StreamToken)
            .WithMany()
            .HasForeignKey(s => s.StreamTokenId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
