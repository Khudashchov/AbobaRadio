using Microsoft.EntityFrameworkCore;

namespace AbobaRadio.Data;

/// <summary>
/// EF Core context for the radio database (SQLite, D-003).
/// Entities and migrations are added in stage 3.
/// </summary>
public sealed class RadioDbContext(DbContextOptions<RadioDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RadioDbContext).Assembly);
    }
}
