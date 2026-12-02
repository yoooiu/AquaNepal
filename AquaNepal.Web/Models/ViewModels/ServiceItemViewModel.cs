namespace AquaNepal.Web.Models.ViewModels;

/// <summary>One aquarium service as shown on the public website.</summary>
public record ServiceItemViewModel(
    string Title,
    string Description,
    string Icon,
    string StartingPrice);
