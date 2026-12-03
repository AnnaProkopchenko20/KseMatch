namespace KSEMatch.Application.Models;

public sealed record PostInput(string Title, string Description, string Location, DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt, string SourceUrl, bool RemovePoster, int ExpectedRevision);
public sealed record ProcessedPoster(byte[] Content, string ContentType, int Width, int Height);
public sealed class EventPoster
{
    public Guid EventId { get; set; }
    public byte[] Content { get; set; } = [];
    public string ContentType { get; set; } = "image/webp";
    public int Width { get; set; }
    public int Height { get; set; }
}
public sealed record PosterResult(ProcessedPoster? Poster, string? Error = null);
public enum PostAction { Cancel, Finish }
public sealed record PostResult(bool Success, bool Changed, int Revision = 0, string? Error = null)
{
    public static PostResult Invalid(string error) => new(false, false, Error: error);
}
