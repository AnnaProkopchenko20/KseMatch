namespace KSEMatch.Application.Models;

// Identity data supplied by a trusted adapter after provider-token validation.
public sealed record ExternalIdentityModel(
    string? Subject,
    string? Email,
    bool EmailVerified,
    string? HostedDomain);
