using AbobaRadio.Core.Configuration;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AbobaRadio.Data;

public static class DataServiceCollectionExtensions
{
    /// <summary>
    /// Registers storage options, the SQLite-backed <see cref="RadioDbContext"/>
    /// and the startup migrator. Register the storage folder initializer before this.
    /// </summary>
    public static IServiceCollection AddRadioData(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<StorageOptions>()
            .Bind(configuration.GetSection(StorageOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddDbContext<RadioDbContext>((provider, options) =>
        {
            var storage = provider.GetRequiredService<IOptions<StorageOptions>>().Value;
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = storage.DatabasePath,
            }.ToString();

            options.UseSqlite(connectionString);
        });

        services.AddHostedService<DatabaseMigrator>();

        return services;
    }
}
