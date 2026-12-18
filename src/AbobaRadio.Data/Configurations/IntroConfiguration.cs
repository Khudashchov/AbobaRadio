using AbobaRadio.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AbobaRadio.Data.Configurations;

internal sealed class IntroConfiguration : IEntityTypeConfiguration<Intro>
{
    public void Configure(EntityTypeBuilder<Intro> builder)
    {
        builder.HasOne(i => i.Track)
            .WithOne(t => t.Intro)
            .HasForeignKey<Intro>(i => i.TrackId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(i => i.Text).HasMaxLength(1000);
        builder.Property(i => i.TelegramFileId).HasMaxLength(256);
        builder.Property(i => i.FilePath).HasMaxLength(1024);
    }
}
