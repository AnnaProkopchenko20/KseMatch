using System.Net.Mail;

namespace KSEMatch.Infrastructure.Configuration;

public sealed class InterestEmailOptions
{
    public bool Enabled { get; set; }
    public string BrevoApiKey { get; set; } = "";
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "KSEMatch";

    public static bool IsEmailAddress(string? value) =>
        value is { Length: > 0 and <= 254 } && MailAddress.TryCreate(value, out var address) && address.Address == value;
}
