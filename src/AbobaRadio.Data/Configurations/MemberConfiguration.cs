using AbobaRadio.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AbobaRadio.Data.Configurations;

internal sealed class MemberConfiguration : IEntityTypeConfiguration<Member>
{
    public void Configure(EntityTypeBuilder<Member> builder)
    {
        builder.HasIndex(m => m.TelegramUserId).IsUnique();
        builder.Property(m => m.Username).HasMaxLength(64);
        builder.Property(m => m.DisplayName).HasMaxLength(256);
        builder.Property(m => m.LanguageCode).HasMaxLength(16);
    }
}
