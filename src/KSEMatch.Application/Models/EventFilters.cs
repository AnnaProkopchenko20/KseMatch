using System.ComponentModel.DataAnnotations;

namespace KSEMatch.Application.Models;

public enum EventCategory
{
    Academic = 1,
    [Display(Name = "Arts & culture")]
    ArtsAndCulture,
    [Display(Name = "Sports & recreation")]
    SportsAndRecreation,
    [Display(Name = "Social & community")]
    SocialAndCommunity,
    Other
}

public sealed record EventFilters(string? Search, string? Place, EventCategory? Category, string? Person);
