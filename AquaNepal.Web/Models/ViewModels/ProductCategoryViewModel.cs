namespace AquaNepal.Web.Models.ViewModels;

/// <summary>A product category shown on the public website.</summary>
public record ProductCategoryViewModel(
    string Name,
    string Description,
    string Icon,
    string Examples);
