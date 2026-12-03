namespace KSEMatch.Web.Configuration;

public sealed class RequestProtectionOptions
{
    public const int MaximumBodyBytes = 32 * 1024;
    public const int MaximumUploadBodyBytes = Application.Services.IPosterProcessor.MaximumUploadBytes + 64 * 1024;
    public int ConcurrentRequests { get; set; } = 8;
    public int TotalRequestsPerMinute { get; set; } = 600;
    public int SignInStartsPerMinute { get; set; } = 30;
    public int ReadsPerUserPerMinute { get; set; } = 120;
    public int WritesPerUserPerMinute { get; set; } = 20;
}
