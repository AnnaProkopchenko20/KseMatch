using KSEMatch.Infrastructure.Analytics;

namespace KSEMatch.Web.Middleware;

public sealed class AnalyticsFlushMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context, AnalyticsRequestState state, AnalyticsFlush flush)
    {
        // Finish the response first. Render may suspend an idle service before a
        // periodic batch flush, so give queued events a bounded delivery attempt.
        context.Response.OnCompleted(() => state.Queued ? flush.FlushAsync() : Task.CompletedTask);
        return next(context);
    }
}
