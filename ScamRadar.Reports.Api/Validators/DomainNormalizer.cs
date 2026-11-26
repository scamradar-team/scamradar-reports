namespace ScamRadar.Reports.Api.Validators;

public sealed class DomainNormalizer
{
    public string NormalizeDomain(string domain)
    {
        if (string.IsNullOrWhiteSpace(domain))
        {
            throw new ArgumentException("Domain is required.", nameof(domain));
        }

        try { return new System.Globalization.IdnMapping().GetAscii(domain.Trim().TrimEnd('.')).ToLowerInvariant(); }
        catch (ArgumentException) { return string.Empty; }
    }

    public bool IsDomainValid(string domain)
    {
        if (string.IsNullOrWhiteSpace(domain) || domain.Length > 253)
        {
            return false;
        }

        var labels = domain.Split('.');
        return labels.Length > 1 && labels[^1].Length >= 2 && !System.Net.IPAddress.TryParse(domain, out _) && labels.All(label =>
            label.Length is > 0 and <= 63 &&
            label[0] != '-' &&
            label[^1] != '-' &&
            label.All(character => char.IsAsciiLetterOrDigit(character) || character == '-'));
    }
}
