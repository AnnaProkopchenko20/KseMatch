namespace KSEMatch.Infrastructure.Persistence;

internal sealed class EventInterestEmail
{
    public Guid RecipientId { get; set; }
    public Guid EventId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? AttemptedAt { get; set; }
}
