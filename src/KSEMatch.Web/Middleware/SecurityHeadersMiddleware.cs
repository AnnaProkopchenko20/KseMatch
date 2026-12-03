using KSEMatch.Application.Settings;
using Microsoft.Extensions.Options;

namespace KSEMatch.Web.Middleware;

public sealed class SecurityHeadersMiddleware(RequestDelegate next, IHostEnvironment environment, IOptions<EventFlowSettings> eventSettings)
{
    public Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        // Match antiforgery's required headers without repetitive override warnings.
        headers.CacheControl = "no-cache, no-store";
        headers.Pragma = "no-cache";
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "no-referrer";
        // form-action includes Google's account chooser because browsers apply
        // this policy to the redirect following our login form POST, too.
        var slackOrigin = eventSettings.Value.SlackConfigured
            ? " " + new Uri(eventSettings.Value.SlackWorkspaceUrl).GetLeftPart(UriPartial.Authority) + " https://app.slack.com https://slack.com" : "";
        headers["Content-Security-Policy"] = "default-src 'self'; img-src 'self' blob:; style-src 'self'; script-src 'self'; connect-src 'self'; form-action 'self' https://accounts.google.com" + slackOrigin + "; base-uri 'none'; frame-ancestors 'none'; object-src 'none'";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        if (!environment.IsDevelopment()) headers.StrictTransportSecurity = "max-age=31536000";
        return next(context);
    }
}
