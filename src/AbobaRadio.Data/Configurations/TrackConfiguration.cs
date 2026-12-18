using AbobaRadio.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AbobaRadio.Data.Configurations;

internal sealed class TrackConfiguration : IEntityTypeConfiguration<Track>
{
    public void Configure(EntityTypeBuilder<Track> builder)
    {
        builder.Property(t => t.Title).HasMaxLength(512);
        builder.Property(t => t.Artist).HasMaxLength(512);
        builder.Property(t => t.SourceUrl).HasMaxLength(2048);
        builder.Property(t => t.TelegramFileId).HasMaxLength(256);
        builder.Property(t => t.FilePath).HasMaxLength(1024);

        builder.HasOne(t => t.AddedBy)
            .WithMany(m => m.Tracks)
            .HasForeignKey(t => t.AddedById)
            .OnDelete(DeleteBehavior.SetNull);

        // Archiving and chart refresh scan by source, state and age (D-014).
        builder.HasIndex(t => new { t.Source, t.State, t.AddedAt });
    }
}
