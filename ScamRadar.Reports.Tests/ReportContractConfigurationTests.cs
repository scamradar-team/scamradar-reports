using ScamRadar.Reports.Api.Models;
using ScamRadar.Reports.Api.Validators;

namespace ScamRadar.Reports.Tests;

public sealed class ReportContractConfigurationTests
{
    [Fact]
    public void DatabaseSettingsUsesEnvironmentOverrides()
    {
        Environment.SetEnvironmentVariable("POSTGRES_HOST", "postgres");
        Environment.SetEnvironmentVariable("POSTGRES_PORT", "5432");
        Environment.SetEnvironmentVariable("POSTGRES_DB", "scamradar_reports");
        Environment.SetEnvironmentVariable("POSTGRES_USER", "scamradar");
        Environment.SetEnvironmentVariable("POSTGRES_PASSWORD", "change_me");

        var settings = DatabaseSettings.FromEnvironment();

        Assert.Equal("postgres", settings.Host);
        Assert.Equal(5432, settings.Port);
        Assert.Equal("scamradar_reports", settings.DatabaseName);
        Assert.Contains("Password=change_me;", settings.ToConnectionString());
    }

    [Fact]
    public void DomainNormalizerRemovesTrailingDotAndLowercasesDomain()
    {
        var normalizer = new DomainNormalizer();

        var normalized = normalizer.NormalizeDomain("Example.COM.");

        Assert.Equal("example.com", normalized);
        Assert.True(normalizer.IsDomainValid(normalized));
    }

    [Fact]
    public void ReportRequestValidatorRejectsEmptyDomain()
    {
        var validator = new ReportRequestValidator();

        var exception = Assert.Throws<ArgumentException>(() => validator.ValidateDomain(string.Empty));
        Assert.Equal("domain", exception.ParamName);
    }

    [Fact]
    public void ReportRequestValidatorAcceptsAdministrativeStatus()
    {
        var validator = new ReportRequestValidator();

        validator.ValidateAdministrativeStatus(ReportReviewStatus.Validated);

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => validator.ValidateAdministrativeStatus(ReportReviewStatus.Unspecified));
        Assert.Equal("status", exception.ParamName);
    }
}
