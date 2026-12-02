using System.Data.Common;

namespace KSEMatch.Web.Middleware;

public sealed class DatabaseUnavailableMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try { await next(context); }
        catch (DbException) when (!context.Response.HasStarted)
        {
            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            context.Response.ContentType = "text/plain; charset=utf-8";
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.RetryAfter = "30";
            await context.Response.WriteAsync("KSEMatch cannot reach its database right now. Your request was not confirmed. Please try again shortly.");
        }
    }
}
