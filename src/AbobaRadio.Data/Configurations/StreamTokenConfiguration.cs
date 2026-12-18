using AbobaRadio.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AbobaRadio.Data.Configurations;

internal sealed class StreamTokenConfiguration : IEntityTypeConfiguration<StreamToken>
{
    public void Configure(EntityTypeBuilder<StreamToken> builder)
    {
        builder.Property(t => t.Value).HasMaxLength(64);
        builder.HasIndex(t => t.Value).IsUnique();

        // At most one active token per member.
        builder.HasIndex(t => t.MemberId)
            .IsUnique()
            .HasFilter("\"RevokedAt\" IS NULL")
            .HasDatabaseName("IX_StreamTokens_MemberId_Active");

        builder.HasOne(t => t.Member)
            .WithMany(m => m.StreamTokens)
            .HasForeignKey(t => t.MemberId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
