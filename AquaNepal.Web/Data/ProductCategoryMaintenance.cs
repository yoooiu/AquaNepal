using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Data;

/// <summary>
/// Keeps the shop's category reference data in step with the business's current
/// range. Categories removed from the public shop are paused rather than deleted,
/// so their products and past orders stay intact. Applying the same statements on
/// every startup makes the change reach databases that were seeded earlier.
/// The step is idempotent: it only writes rows whose values are still out of date.
/// </summary>
public static class ProductCategoryMaintenance
{
    public const string FilterMediaName = "Filter Media";
    public const string FilterMediaSlug = "filters-media";

    /// <summary>Categories no longer offered on the public product page.</summary>
    public static readonly string[] RetiredSlugs =
    {
        "pumps-aeration",
        "heaters-chillers",
        "water-care"
    };

    /// <returns>How many category rows were changed.</returns>
    public static async Task<int> ApplyAsync(
        ApplicationDbContext dbContext,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        var changed = 0;

        var filterMedia = await dbContext.ProductCategories
            .FirstOrDefaultAsync(
                category => category.Slug == FilterMediaSlug,
                cancellationToken);

        if (filterMedia is not null && filterMedia.Name != FilterMediaName)
        {
            filterMedia.Name = FilterMediaName;
            changed++;
        }

        var retired = await dbContext.ProductCategories
            .Where(category => RetiredSlugs.Contains(category.Slug) && category.IsActive)
            .ToListAsync(cancellationToken);

        foreach (var category in retired)
        {
            category.IsActive = false;
            changed++;
        }

        if (changed > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Normalised {Count} product category record(s).", changed);
        }

        return changed;
    }
}
