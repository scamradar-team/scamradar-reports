using ScamRadar.Reports.Api.Models;

namespace ScamRadar.Reports.Api.Validators;

public sealed class ReportRequestValidator
{
    public void ValidateDomain(string domain)
    {
        if (string.IsNullOrWhiteSpace(domain))
        {
            throw new ArgumentException("The domain cannot be empty.", nameof(domain));
        }
    }

    public void ValidateAdministrativeStatus(ReportReviewStatus status)
    {
        if (status is ReportReviewStatus.Unspecified)
        {
            throw new ArgumentOutOfRangeException(nameof(status), "A review status is required.");
        }
    }
}
