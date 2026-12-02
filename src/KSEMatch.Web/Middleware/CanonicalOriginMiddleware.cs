using KSEMatch.Web.Configuration;
using Microsoft.Extensions.Options;

namespace KSEMatch.Web.Middleware;

public sealed class CanonicalOriginMiddleware(RequestDelegate next, IOptions<SiteOptions> settings)
{
    private readonly Uri origin = new(settings.Value.PublicOrigin);

    public Task InvokeAsync(HttpContext context)
    {
        // Render's liveness probe contains no private data and may use an internal host.
        if (context.Request.Path == "/healthz") return next(context);
        if (!string.Equals(context.Request.Host.Host, origin.Host, StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return Task.CompletedTask;
        }
        // Derive HTTPS callback URLs from explicit configuration rather than
        // accepting user-controlled forwarded headers behind the TLS proxy.
        context.Request.Scheme = origin.Scheme;
        context.Request.Host = new HostString(origin.Authority);
        return next(context);
    }
}
