using System.Security.Claims;
using KSEMatch.Application.Analytics;
using KSEMatch.Infrastructure.Authentication;
using KSEMatch.Web.Pages.Events;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace KSEMatch.Web.Filters;

public sealed class ProductAnalyticsPageFilter(IProductAnalytics analytics, TimeProvider clock) : IAsyncPageFilter
{
    public Task OnPageHandlerSelectionAsync(PageHandlerSelectedContext context) => Task.CompletedTask;

    public async Task OnPageHandlerExecutionAsync(PageHandlerExecutingContext context, PageHandlerExecutionDelegate next)
    {
        var executed = await next();
        var http = context.HttpContext;
        // Explicit allowlist; validation redisplays, POST/HEAD requests and redirects
        // must not look like successful event discovery.
        if (!HttpMethods.IsGet(http.Request.Method) || executed.Canceled || executed.Exception is not null ||
            executed.Result is not PageResult || context.HandlerMethod?.MethodInfo.Name != "OnGetAsync" ||
            http.User.Identity?.IsAuthenticated != true ||
            !Guid.TryParse(http.User.FindFirstValue(AuthenticationDefaults.UserIdClaim), out var actorId)) return;

        if (context.HandlerInstance is IndexModel index)
            analytics.TryCapture(new(ProductEvent.EventsOpened, actorId, clock.GetUtcNow(), Past: index.Past));
        else if (context.HandlerInstance is DetailsModel details && details.Event is { } item)
            analytics.TryCapture(new(ProductEvent.EventOpened, actorId, clock.GetUtcNow(), item.Id));
    }
}
