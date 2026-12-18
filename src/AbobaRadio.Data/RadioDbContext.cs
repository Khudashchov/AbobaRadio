using AbobaRadio.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace AbobaRadio.Data;

/// <summary>EF Core context for the radio database (SQLite, D-003, D-025).</summary>
public sealed class RadioDbContext(DbContextOptions<RadioDbContext> options) : DbContext(options)
{
    public DbSet<Member> Members => Set<Member>();

    public DbSet<Track> Tracks => Set<Track>();

    public DbSet<Intro> Intros => Set<Intro>();

    public DbSet<PlaylistSlot> PlaylistSlots => Set<PlaylistSlot>();

    public DbSet<Play> Plays => Set<Play>();

    public DbSet<SkipVote> SkipVotes => Set<SkipVote>();

    public DbSet<StreamToken> StreamTokens => Set<StreamToken>();

    public DbSet<ListenSession> ListenSessions => Set<ListenSession>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();

        // Enums as text keep the database readable and safe to reorder.
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(32);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RadioDbContext).Assembly);
    }
}
