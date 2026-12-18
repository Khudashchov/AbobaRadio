using AbobaRadio.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AbobaRadio.Data.Configurations;

internal sealed class PlaylistSlotConfiguration : IEntityTypeConfiguration<PlaylistSlot>
{
    public void Configure(EntityTypeBuilder<PlaylistSlot> builder)
    {
        builder.HasKey(s => s.TrackId);
        builder.HasIndex(s => s.Position).IsUnique();

        builder.HasOne(s => s.Track)
            .WithOne(t => t.Slot)
            .HasForeignKey<PlaylistSlot>(s => s.TrackId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(s => s.MovedBy)
            .WithMany()
            .HasForeignKey(s => s.MovedById)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
