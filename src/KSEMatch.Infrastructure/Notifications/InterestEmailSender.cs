using System.Net.Http.Json;
using KSEMatch.Infrastructure.Configuration;
using KSEMatch.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace KSEMatch.Infrastructure.Notifications;

public sealed class InterestEmailSender(
    IServiceScopeFactory scopes, IHttpClientFactory clients, IOptions<InterestEmailOptions> options,
    Uri publicOrigin, TimeProvider clock, ILogger<InterestEmailSender> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15), clock);
        do
        {
            try { await SendNextAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception ex) { logger.LogWarning("Interest email processing failed ({ErrorType}).", ex.GetType().Name); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task SendNextAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var factory = scope.ServiceProvider.GetService<IDbContextFactory<KseMatchDbContext>>();
        if (factory is null) return;
        await using var db = await factory.CreateDbContextAsync(ct);
        var item = await db.EventInterestEmails.AsNoTracking().Where(x => x.AttemptedAt == null)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.EventId).ThenBy(x => x.RecipientId).FirstOrDefaultAsync(ct);
        if (item is null) return;

        var now = clock.GetUtcNow();
        // Claim once. If delivery is ambiguous after a timeout or restart, a retry
        // could deliver twice. Keep the claim as the event's deduplication record.
        var claimed = await db.EventInterestEmails
            .Where(x => x.EventId == item.EventId && x.RecipientId == item.RecipientId && x.AttemptedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AttemptedAt, now), ct);
        if (claimed == 0) return;

        var message = await (from e in db.Events
                             from u in db.Users
                             where e.Id == item.EventId && u.Id == item.RecipientId &&
                                 e.IsPublished && !e.IsCancelled &&
                                 (e.CreatorId == null || db.Users.Any(host => host.Id == e.CreatorId && host.IsPublished && !host.IsDisabled)) &&
                                 (e.StartsAt == null || e.StartsAt > now) &&
                                 (e.EndsAt == null || e.EndsAt > now) &&
                                 (e.OutcomeConfirmedEndedAt == null || e.OutcomeConfirmedEndedAt > now) &&
                                 u.IsPublished && !u.IsDisabled && u.InterestNotificationEmail != null &&
                                 db.Interests.Any(i => i.EventId == e.Id && i.UserId == u.Id && i.IsActive) &&
                                 db.Interests.Any(i => i.EventId == e.Id && i.UserId != u.Id && i.IsActive &&
                                     db.Users.Any(peer => peer.Id == i.UserId && peer.IsPublished && !peer.IsDisabled))
                             select new { e.Title, Email = u.InterestNotificationEmail })
            .SingleOrDefaultAsync(ct);
        if (message is null) return;

        var settings = options.Value;
        var link = new Uri(publicOrigin, $"/events/{item.EventId:D}");
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
        request.Headers.Add("api-key", settings.BrevoApiKey);
        request.Content = JsonContent.Create(new
        {
            sender = new { email = settings.FromAddress, name = settings.FromName },
            to = new[] { new { email = message.Email, contactPixelTrackingConsent = false } },
            subject = "Someone else is interested in your KSEMatch event",
            textContent = $"Someone else is interested in {message.Title}.\n\n" +
                $"Open KSEMatch to see who's interested: {link}\n\n" +
                $"Manage these emails in your profile: {new Uri(publicOrigin, "/profile")}"
        });
        using var client = clients.CreateClient("BrevoInterestEmail");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
            logger.LogWarning("Brevo rejected an interest email with HTTP {StatusCode}.", (int)response.StatusCode);
    }
}
