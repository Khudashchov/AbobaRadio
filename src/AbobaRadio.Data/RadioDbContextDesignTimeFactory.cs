using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AbobaRadio.Data;

/// <summary>Lets <c>dotnet ef</c> build the context without starting the server (which needs a bot token).</summary>
internal sealed class RadioDbContextDesignTimeFactory : IDesignTimeDbContextFactory<RadioDbContext>
{
    public RadioDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<RadioDbContext>()
            .UseSqlite("Data Source=design-time.db")
            .Options;

        return new RadioDbContext(options);
    }
}
