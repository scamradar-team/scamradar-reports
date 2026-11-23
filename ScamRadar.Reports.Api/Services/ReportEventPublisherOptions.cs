namespace ScamRadar.Reports.Api.Services;

public sealed class ReportEventPublisherOptions
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 5672;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string Exchange { get; set; } = "tracking.events";
    public string Queue { get; set; } = "tracking.reports";
    public string RoutingKey { get; set; } = "reports.changed";
    public int MaxAttempts { get; set; } = 3;
    public int TimeoutSeconds { get; set; } = 5;
    public int RetryDelayMilliseconds { get; set; } = 200;
}
