using Microsoft.Extensions.Configuration;
using ScamRadar.Reports.Api;
using ScamRadar.Reports.Api.Models;
using ScamRadar.Reports.Api.Validators;

namespace ScamRadar.Reports.Tests;

public sealed class ReportContractConfigurationTests
{
    [Fact]
    public void DatabaseSettingsUsesSecureConfigurationValues()
    {
        var password = Guid.NewGuid().ToString("N");
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["POSTGRES_HOST"] = "postgres",
            ["POSTGRES_PORT"] = "5432",
            ["POSTGRES_DB"] = "scamradar_reports",
            ["POSTGRES_USER"] = "scamradar",
            ["POSTGRES_PASSWORD"] = password
        }).Build();

        var settings = DatabaseSettings.FromConfiguration(configuration);
        var connectionString = settings.ToConnectionString();

        Assert.Equal("postgres", settings.Host);
        Assert.Equal(5432, settings.Port);
        Assert.Equal("scamradar_reports", settings.DatabaseName);
        Assert.Contains($"Password={password}", connectionString);
    }

    [Fact]
    public void DatabaseSettingsRejectsMissingPassword()
    {
        var settings = new DatabaseSettings();

        Assert.Throws<InvalidOperationException>(() => settings.ToConnectionString());
    }

    [Fact]
    public void DatabaseSettingsRejectsMissingConnectionConfiguration()
    {
        var configuration = new ConfigurationBuilder().Build();

        Assert.Throws<InvalidOperationException>(
            () => DatabaseSettings.ResolveConnectionString(configuration));
    }

    [Fact]
    public void DatabaseSettingsRejectsPlaceholderValues()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["POSTGRES_HOST"] = "postgres",
            ["POSTGRES_DB"] = "reports",
            ["POSTGRES_USER"] = "reports",
            ["POSTGRES_PASSWORD"] = "<POSTGRES_PASSWORD>"
        }).Build();

        Assert.Throws<InvalidOperationException>(
            () => DatabaseSettings.ResolveConnectionString(configuration));
    }

    [Fact]
    public void DatabaseSettingsResolvesDirectConnectionString()
    {
        const string connectionString =
            "Host=postgres;Port=5432;Database=reports;Username=reports;Password=test-only-value";
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:ReportsDb"] = connectionString
        }).Build();

        var resolved = DatabaseSettings.ResolveConnectionString(configuration);
        var settings = new Npgsql.NpgsqlConnectionStringBuilder(resolved);

        Assert.Equal("postgres", settings.Host);
        Assert.Equal("reports", settings.Database);
        Assert.Equal("test-only-value", settings.Password);
    }

    [Fact]
    public void DatabaseSettingsResolvesJobEnvironmentVariables()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["POSTGRES_HOST"] = "postgres-reports",
            ["POSTGRES_PORT"] = "5432",
            ["POSTGRES_DB"] = "reports",
            ["POSTGRES_USER"] = "reports",
            ["POSTGRES_PASSWORD"] = "test-only-value"
        }).Build();

        var resolved = DatabaseSettings.ResolveConnectionString(configuration);
        var settings = new Npgsql.NpgsqlConnectionStringBuilder(resolved);

        Assert.Equal("postgres-reports", settings.Host);
        Assert.Equal("reports", settings.Database);
        Assert.Equal("test-only-value", settings.Password);
    }

    [Fact]
    public void DomainNormalizerRemovesTrailingDotAndLowercasesDomain()
    {
        var normalizer = new DomainNormalizer();

        var normalized = normalizer.NormalizeDomain("Example.COM.");

        Assert.Equal("example.com", normalized);
        Assert.True(normalizer.IsDomainValid(normalized));
        Assert.False(normalizer.IsDomainValid("invalid"));
        Assert.False(normalizer.IsDomainValid("example..com"));
        Assert.False(normalizer.IsDomainValid("bad_domain.com"));
    }

    [Fact]
    public void ReportRequestValidatorRejectsEmptyDomainAndUnspecifiedStatus()
    {
        var validator = new ReportRequestValidator();

        var domainException = Assert.Throws<ArgumentException>(() => validator.ValidateDomain(string.Empty));
        var statusException = Assert.Throws<ArgumentOutOfRangeException>(
            () => validator.ValidateAdministrativeStatus(ReportReviewStatus.Unspecified));

        Assert.Equal("domain", domainException.ParamName);
        Assert.Equal("status", statusException.ParamName);
        validator.ValidateAdministrativeStatus(ReportReviewStatus.Validated);
        validator.ValidateAdministrativeStatus(ReportReviewStatus.Discarded);
        Assert.Throws<ArgumentOutOfRangeException>(
            () => validator.ValidateAdministrativeStatus(ReportReviewStatus.Pending));
    }

    [Fact]
    public void GrpcContractKeepsExistingMethodsAndAddsAntecedentFields()
    {
        var service = ReportsReflection.Descriptor.Services.Single(item => item.Name == "Reports");
        var methods = service.Methods.Select(item => item.Name).ToHashSet();

        Assert.Contains("NormalizeDomain", methods);
        Assert.Contains("GetReportDetail", methods);
        Assert.Contains("ListReportHistory", methods);
        Assert.Contains("ReviewAdministrative", methods);
        Assert.Equal(8, ReportDetail.Descriptor.FindFieldByName("evidence_references").FieldNumber);
        Assert.Equal(4, ReportHistoryResponse.Descriptor.FindFieldByName("pending_items").FieldNumber);
        Assert.Equal(5, ReportHistoryResponse.Descriptor.FindFieldByName("validated_items").FieldNumber);
    }
}
