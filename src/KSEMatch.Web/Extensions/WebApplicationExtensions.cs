using KSEMatch.Web.Middleware;
using KSEMatch.Web.Configuration;

namespace KSEMatch.Web.Extensions;

public static class WebApplicationExtensions
{
    public static void ConfigureHosting(this WebApplicationBuilder builder)
    {
        builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = RequestProtectionOptions.MaximumUploadBodyBytes);
        var port = builder.Configuration["PORT"];
        if (string.IsNullOrEmpty(port)) return;
        if (!int.TryParse(port, out var number) || number is < 1 or > 65535)
            throw new InvalidOperationException("PORT must be a valid TCP port.");
        builder.WebHost.UseUrls($"http://0.0.0.0:{number}");
    }

    public static void UseWebPipeline(this WebApplication app)
    {
        app.UseMiddleware<CanonicalOriginMiddleware>();
        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseExceptionHandler("/error");
        app.UseStatusCodePagesWithReExecute("/error", "?status={0}");
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = file =>
            {
                // Only shipped wwwroot assets: authenticated HTML retains no-store.
                file.Context.Response.Headers.CacheControl = "public, max-age=3600";
                file.Context.Response.Headers.Remove("Pragma");
            }
        });
        app.MapWhen(context => context.Request.Path == "/healthz", health => health.Run(async context =>
        {
            if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
            { context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed; return; }
            context.Response.ContentType = "text/plain; charset=utf-8";
            if (!HttpMethods.IsHead(context.Request.Method)) await context.Response.WriteAsync("healthy");
        }));
        app.UseRouting();
        app.UseMiddleware<RequestAdmissionMiddleware>();
        if (app.Configuration.GetValue<bool>("Analytics:Enabled")) app.UseMiddleware<AnalyticsFlushMiddleware>();
        app.UseMiddleware<DatabaseUnavailableMiddleware>();
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();
        app.MapRazorPages();
    }
}
