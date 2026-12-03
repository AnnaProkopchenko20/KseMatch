using KSEMatch.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace KSEMatch.Web.Pages.Events;
public sealed class PosterModel : EventPageModel
{
    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var image = await HttpContext.RequestServices.GetRequiredService<ICommunityPostStore>().GetPosterAsync(id, ct);
        return image is null ? NotFound() : File(image.Content, "image/webp");
    }
}
