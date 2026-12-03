namespace AquaNepal.Web.Models.ViewModels;

/// <summary>
/// One aquarium service as shown on the public website. The slug is the
/// catalogue's stable key, so a card can link to the booking page by slug
/// without depending on the display name an administrator may change.
/// </summary>
public record ServiceItemViewModel(
    string Title,
    string Slug,
    string Description,
    string Icon,
    string StartingPrice);
