namespace ScamRadar.Reports.Api.Validators;

public sealed class DomainNormalizer
{
    public string NormalizeDomain(string domain)
    {
        if (string.IsNullOrWhiteSpace(domain))
        {
            throw new ArgumentException("Domain is required.", nameof(domain));
        }

        return domain.Trim().TrimEnd('.').ToLowerInvariant();
    }

    public bool IsDomainValid(string domain)
    {
        if (string.IsNullOrWhiteSpace(domain))
        {
            return false;
        }

        return domain.Contains('.') && domain.All(character =>
            char.IsLetterOrDigit(character) || character == '.' || character == '-' || character == '_');
    }
}
