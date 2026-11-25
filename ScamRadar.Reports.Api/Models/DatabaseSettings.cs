using Npgsql;

namespace ScamRadar.Reports.Api.Models;

public sealed class DatabaseSettings
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 5432;
    public string DatabaseName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    public static DatabaseSettings FromConfiguration(IConfiguration configuration)
    {
        return new DatabaseSettings
        {
            Host = configuration["POSTGRES_HOST"] ?? configuration["Database:Host"] ?? string.Empty,
            Port = ParsePort(configuration["POSTGRES_PORT"] ?? configuration["Database:Port"]),
            DatabaseName = configuration["POSTGRES_DB"] ?? configuration["Database:DatabaseName"] ?? string.Empty,
            Username = configuration["POSTGRES_USER"] ?? configuration["Database:Username"] ?? string.Empty,
            Password = configuration["POSTGRES_PASSWORD"] ?? configuration["Database:Password"] ?? string.Empty
        };
    }

    public static string ResolveConnectionString(IConfiguration configuration)
    {
        var directValue = configuration["ConnectionStrings:ReportsDb"] ?? configuration["DATABASE_URL"];
        return directValue is null
            ? FromConfiguration(configuration).ToConnectionString()
            : ParseConnectionString(directValue);
    }

    public string ToConnectionString()
    {
        ValidateValue(Host, "POSTGRES_HOST");
        ValidateValue(DatabaseName, "POSTGRES_DB");
        ValidateValue(Username, "POSTGRES_USER");
        ValidateValue(Password, "POSTGRES_PASSWORD");
        if (Port is < 1 or > 65535)
        {
            throw new InvalidOperationException("A valid PostgreSQL port must be provided through configuration.");
        }

        return CreateBuilder()
            .ConnectionString;

        NpgsqlConnectionStringBuilder CreateBuilder() => new()
        {
            Host = Host,
            Port = Port,
            Database = DatabaseName,
            Username = Username,
            Password = Password
        };
    }

    private static string ParseConnectionString(string value)
    {
        ValidateValue(value, "ConnectionStrings__ReportsDb or DATABASE_URL");
        var builder = value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)
            ? ParseDatabaseUrl(value)
            : new NpgsqlConnectionStringBuilder(value);

        ValidateValue(builder.Host, "PostgreSQL host");
        ValidateValue(builder.Database, "PostgreSQL database");
        ValidateValue(builder.Username, "PostgreSQL username");
        ValidateValue(builder.Password, "PostgreSQL password");
        return builder.ConnectionString;
    }

    private static NpgsqlConnectionStringBuilder ParseDatabaseUrl(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.UserInfo.Length == 0)
        {
            throw new InvalidOperationException("DATABASE_URL must be a PostgreSQL URL with configured credentials.");
        }

        var credentials = uri.UserInfo.Split(':', 2);
        if (credentials.Length != 2)
        {
            throw new InvalidOperationException("DATABASE_URL must include a username and password.");
        }

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort ? 5432 : uri.Port,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(credentials[0]),
            Password = Uri.UnescapeDataString(credentials[1])
        };

        foreach (var parameter in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = parameter.Split('=', 2);
            if (pair.Length != 2)
            {
                throw new InvalidOperationException("DATABASE_URL query parameters must use key=value format.");
            }

            builder[Uri.UnescapeDataString(pair[0])] = Uri.UnescapeDataString(pair[1]);
        }

        return builder;
    }

    private static int ParsePort(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return 5432;
        }

        if (int.TryParse(value, out var port) && port is >= 1 and <= 65535)
        {
            return port;
        }

        throw new InvalidOperationException("A valid PostgreSQL port must be provided through configuration.");
    }

    private static void ValidateValue(string? value, string setting)
    {
        if (value is null || string.IsNullOrWhiteSpace(value) || value.Contains('<') || value.Contains('>')
            || value.Contains("${", StringComparison.Ordinal) || value.Contains("{{", StringComparison.Ordinal)
            || value.Contains("}}", StringComparison.Ordinal)
            || value.Contains("changeme", StringComparison.OrdinalIgnoreCase)
            || value.Contains("replace_me", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"{setting} is missing, empty, or contains a placeholder.");
        }
    }
}
