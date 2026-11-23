namespace ScamRadar.Reports.Api.Services;

public sealed class ReportEventTransportException : Exception
{
    public ReportEventTransportException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
