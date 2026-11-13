using Npgsql;

namespace ScamRadar.Reports.Api.Models;

public sealed class DatabaseSettings
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5432;
    public string DatabaseName { get; set; } = "scamradar_reports";
    public string Username { get; set; } = "scamradar";
    public string Password { get; set; } = string.Empty;

    public static DatabaseSettings FromConfiguration(IConfiguration configuration)
    {
        return new DatabaseSettings
        {
            Host = configuration["POSTGRES_HOST"] ?? configuration["Database:Host"] ?? "localhost",
            Port = int.TryParse(configuration["POSTGRES_PORT"] ?? configuration["Database:Port"], out var port) ? port : 5432,
            DatabaseName = configuration["POSTGRES_DB"] ?? configuration["Database:DatabaseName"] ?? "scamradar_reports",
            Username = configuration["POSTGRES_USER"] ?? configuration["Database:Username"] ?? "scamradar",
            Password = configuration["POSTGRES_PASSWORD"] ?? configuration["Database:Password"] ?? string.Empty
        };
    }

    public string ToConnectionString()
    {
        if (string.IsNullOrWhiteSpace(Password))
        {
            throw new InvalidOperationException("The PostgreSQL password must be provided through secure configuration.");
        }

        return new NpgsqlConnectionStringBuilder
        {
            Host = Host,
            Port = Port,
            Database = DatabaseName,
            Username = Username,
            Password = Password
        }.ConnectionString;
    }
}
