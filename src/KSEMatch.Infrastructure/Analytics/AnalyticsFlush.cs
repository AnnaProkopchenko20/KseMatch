using Microsoft.Extensions.Hosting;
using PostHog;

namespace KSEMatch.Infrastructure.Analytics;

public sealed class AnalyticsFlush(IPostHogClient client, AnalyticsDiagnostics diagnostics) : IHostedService
{
    private readonly object gate = new();
    private Task? pending;
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StopAsync(CancellationToken cancellationToken) => FlushAsync(cancellationToken);

    public async Task FlushAsync(CancellationToken cancellationToken = default)
    {
        Task batch;
        lock (gate)
        {
            // Reuse an in-flight flush. Timing out a caller must not create an
            // unbounded number of SDK flush tasks during a provider outage.
            if (pending is null || pending.IsCompleted) pending = FlushCoreAsync();
            batch = pending;
        }
        try { await batch.WaitAsync(TimeSpan.FromSeconds(3), cancellationToken); }
        catch (Exception) { diagnostics.Warn(); }
    }

    private async Task FlushCoreAsync()
    {
        try { await client.FlushAsync(); }
        catch (Exception) { diagnostics.Warn(); }
    }
}
