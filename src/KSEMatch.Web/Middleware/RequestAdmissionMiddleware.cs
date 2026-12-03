using System.Threading.RateLimiting;
using KSEMatch.Web.Configuration;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

namespace KSEMatch.Web.Middleware;

// Process-wide, before cookie validation/database work. No proxy/IP headers are trusted.
public sealed class RequestAdmissionLimits : IDisposable
{
    public ConcurrencyLimiter Concurrent { get; }
    public FixedWindowRateLimiter Requests { get; }
    public FixedWindowRateLimiter SignIns { get; }

    public RequestAdmissionLimits(IOptions<RequestProtectionOptions> settings)
    {
        var limits = settings.Value;
        Concurrent = new(new() { PermitLimit = limits.ConcurrentRequests, QueueLimit = 0 });
        Requests = Window(limits.TotalRequestsPerMinute);
        SignIns = Window(limits.SignInStartsPerMinute);
    }

    private static FixedWindowRateLimiter Window(int permits) => new(new()
    { PermitLimit = permits, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true });

    public void Dispose() { Concurrent.Dispose(); Requests.Dispose(); SignIns.Dispose(); }

    public static bool IsErrorReexecution(HttpContext context) =>
        context.Features.Get<IStatusCodeReExecuteFeature>() is not null || context.Features.Get<IExceptionHandlerFeature>() is not null;

    public static async Task RejectAsync(HttpContext context, RateLimitLease lease)
    {
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.Response.ContentType = "text/plain; charset=utf-8";
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.RetryAfter = lease.TryGetMetadata(MetadataName.RetryAfter, out var retry)
            ? Math.Max(1, (int)Math.Ceiling(retry.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture) : "5";
        await context.Response.WriteAsync("Too many requests. Please wait a little and try again.", context.RequestAborted);
    }
}

public sealed class RequestAdmissionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, RequestAdmissionLimits limits)
    {
        if (RequestAdmissionLimits.IsErrorReexecution(context)) { await next(context); return; }
        var editorUpload = HttpMethods.IsPost(context.Request.Method) && context.Request.HasFormContentType &&
            context.Request.ContentType!.StartsWith("multipart/form-data", StringComparison.OrdinalIgnoreCase) &&
            (context.Request.Path == "/events/new" || context.Request.Path.StartsWithSegments("/events/edit"));
        var maximumBody = editorUpload ? RequestProtectionOptions.MaximumUploadBodyBytes : RequestProtectionOptions.MaximumBodyBytes;
        if (context.Request.ContentLength > maximumBody)
        {
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            context.Response.ContentType = "text/plain; charset=utf-8";
            await context.Response.WriteAsync("This request is too large. Posters must be up to 5 MB.", context.RequestAborted);
            return;
        }
        var bodyLimit = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (bodyLimit is { IsReadOnly: false }) bodyLimit.MaxRequestBodySize = maximumBody;
        using var request = limits.Requests.AttemptAcquire();
        if (!request.IsAcquired) { await RequestAdmissionLimits.RejectAsync(context, request); return; }
        if (HttpMethods.IsPost(context.Request.Method) && context.Request.Path.StartsWithSegments("/login", StringComparison.OrdinalIgnoreCase))
        {
            using var signIn = limits.SignIns.AttemptAcquire();
            if (!signIn.IsAcquired) { await RequestAdmissionLimits.RejectAsync(context, signIn); return; }
        }
        using var concurrent = limits.Concurrent.AttemptAcquire();
        if (!concurrent.IsAcquired) { await RequestAdmissionLimits.RejectAsync(context, concurrent); return; }
        await next(context);
    }
}
