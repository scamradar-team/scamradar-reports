namespace ScamRadar.Reports.Api.Models;

public sealed class DatabaseSettings
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5432;
    public string DatabaseName { get; set; } = "scamradar_reports";
    public string Username { get; set; } = "scamradar";
    public string Password { get; set; } = "change_me";

    public static DatabaseSettings FromEnvironment()
    {
        return new DatabaseSettings
        {
            Host = Environment.GetEnvironmentVariable("POSTGRES_HOST") ?? "localhost",
            Port = int.TryParse(Environment.GetEnvironmentVariable("POSTGRES_PORT"), out var port) ? port : 5432,
            DatabaseName = Environment.GetEnvironmentVariable("POSTGRES_DB") ?? "scamradar_reports",
            Username = Environment.GetEnvironmentVariable("POSTGRES_USER") ?? "scamradar",
            Password = Environment.GetEnvironmentVariable("POSTGRES_PASSWORD") ?? "change_me"
        };
    }

    public string ToConnectionString()
    {
        return $"Host={Host};Port={Port};Database={DatabaseName};Username={Username};Password={Password};";
    }
}
