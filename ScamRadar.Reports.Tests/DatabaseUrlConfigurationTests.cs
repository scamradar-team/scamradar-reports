using Microsoft.Extensions.Configuration;
using Npgsql;
using ScamRadar.Reports.Api.Models;

namespace ScamRadar.Reports.Tests;

public sealed class DatabaseUrlConfigurationTests
{
    [Fact]
    public void DatabaseSettingsResolvesDatabaseUrlAndQueryOptions()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DATABASE_URL"] =
                "postgresql://reports:test-only-value@postgres-reports:5433/reports?sslmode=Require"
        }).Build();

        var settings = new NpgsqlConnectionStringBuilder(
            DatabaseSettings.ResolveConnectionString(configuration));

        Assert.Equal("postgres-reports", settings.Host);
        Assert.Equal(5433, settings.Port);
        Assert.Equal("reports", settings.Database);
        Assert.Equal(SslMode.Require, settings.SslMode);
    }
}
