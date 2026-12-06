using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels;
using AquaNepal.Web.Models.ViewModels.Content;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Services;

public class ContentService : IContentService
{
    private readonly ApplicationDbContext _db;

    public ContentService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<ContentEntryListItemViewModel>> GetForAdminAsync(ContentKind kind) =>
        await _db.ContentEntries
            .AsNoTracking()
            .Where(entry => entry.Kind == kind)
            .OrderBy(entry => entry.SortOrder)
            .ThenBy(entry => entry.Id)
            .Select(entry => new ContentEntryListItemViewModel
            {
                Id = entry.Id,
                Kind = entry.Kind,
                Title = entry.Title,
                Body = entry.Body,
                ImagePath = entry.ImagePath,
                Author = entry.Author,
                AuthorRole = entry.AuthorRole,
                Rating = entry.Rating,
                IsPublished = entry.IsPublished,
                SortOrder = entry.SortOrder,
                UpdatedAt = entry.UpdatedAt ?? entry.CreatedAt
            })
            .ToListAsync();

    public Task<ContentEntryFormViewModel> NewFormAsync(ContentKind kind) =>
        Task.FromResult(new ContentEntryFormViewModel
        {
            Kind = kind,
            IsPublished = true,
            SortOrder = kind == ContentKind.Gallery ? 0 : 1,
            Rating = 5
        });

    public async Task<ContentEntryFormViewModel?> GetForEditAsync(ContentKind kind, int id)
    {
        var entry = await _db.ContentEntries
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id && item.Kind == kind);

        return entry is null
            ? null
            : new ContentEntryFormViewModel
            {
                Id = entry.Id,
                Kind = entry.Kind,
                Title = entry.Title,
                Body = entry.Body,
                ImagePath = entry.ImagePath,
                Author = entry.Author,
                AuthorRole = entry.AuthorRole,
                Rating = entry.Rating,
                IsPublished = entry.IsPublished,
                SortOrder = entry.SortOrder
            };
    }

    public async Task<ServiceResult> CreateAsync(ContentEntryFormViewModel model)
    {
        var invalid = Validate(model);

        if (invalid is not null)
        {
            return ServiceResult.Fail(invalid);
        }

        var entry = new ContentEntry
        {
            Kind = model.Kind,
            CreatedAt = DateTime.UtcNow
        };

        Apply(entry, model);
        _db.ContentEntries.Add(entry);
        await _db.SaveChangesAsync();

        return ServiceResult.Ok($"{KindName(model.Kind)} entry was added.");
    }

    public async Task<ServiceResult> UpdateAsync(ContentEntryFormViewModel model)
    {
        if (model.Id is null or <= 0)
        {
            return ServiceResult.Fail("That entry could not be found.");
        }

        var entry = await _db.ContentEntries
            .FirstOrDefaultAsync(item => item.Id == model.Id && item.Kind == model.Kind);

        if (entry is null)
        {
            return ServiceResult.Fail("That entry no longer exists.");
        }

        var invalid = Validate(model);

        if (invalid is not null)
        {
            return ServiceResult.Fail(invalid);
        }

        Apply(entry, model);
        entry.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return ServiceResult.Ok($"{KindName(entry.Kind)} entry was updated.");
    }

    public async Task<ServiceResult> DeleteAsync(ContentKind kind, int id)
    {
        var entry = await _db.ContentEntries
            .FirstOrDefaultAsync(item => item.Id == id && item.Kind == kind);

        if (entry is null)
        {
            return ServiceResult.Fail("That entry no longer exists.");
        }

        _db.ContentEntries.Remove(entry);
        await _db.SaveChangesAsync();

        return ServiceResult.Ok($"{KindName(kind)} entry was removed.");
    }

    public async Task<ServiceResult> SetPublishedAsync(ContentKind kind, int id, bool isPublished)
    {
        var entry = await _db.ContentEntries
            .FirstOrDefaultAsync(item => item.Id == id && item.Kind == kind);

        if (entry is null)
        {
            return ServiceResult.Fail("That entry no longer exists.");
        }

        entry.IsPublished = isPublished;
        entry.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return ServiceResult.Ok(isPublished
            ? $"{KindName(kind)} entry is now visible on the website."
            : $"{KindName(kind)} entry is hidden from the website.");
    }

    public async Task<IReadOnlyList<GalleryItemViewModel>> GetGalleryAsync() =>
        await _db.ContentEntries
            .AsNoTracking()
            .Where(entry => entry.Kind == ContentKind.Gallery && entry.IsPublished)
            .OrderBy(entry => entry.SortOrder)
            .ThenBy(entry => entry.Id)
            .Select(entry => new GalleryItemViewModel(
                entry.Title,
                entry.Body,
                entry.ImagePath ?? "/images/gallery-planted.jpg"))
            .ToListAsync();

    public async Task<IReadOnlyList<FaqItemViewModel>> GetFaqsAsync() =>
        await _db.ContentEntries
            .AsNoTracking()
            .Where(entry => entry.Kind == ContentKind.Faq && entry.IsPublished)
            .OrderBy(entry => entry.SortOrder)
            .ThenBy(entry => entry.Id)
            .Select(entry => new FaqItemViewModel(entry.Title, entry.Body))
            .ToListAsync();

    public async Task<IReadOnlyList<TestimonialViewModel>> GetTestimonialsAsync() =>
        await _db.ContentEntries
            .AsNoTracking()
            .Where(entry => entry.Kind == ContentKind.Testimonial && entry.IsPublished)
            .OrderBy(entry => entry.SortOrder)
            .ThenByDescending(entry => entry.Id)
            .Select(entry => new TestimonialViewModel(
                entry.Body,
                string.IsNullOrWhiteSpace(entry.Author) ? entry.Title : entry.Author,
                entry.AuthorRole ?? "Customer",
                entry.Rating))
            .ToListAsync();

    public async Task<ProductReviewsViewModel> GetProductReviewsAsync(int productId)
    {
        var reviews = await _db.ProductReviews
            .AsNoTracking()
            .Where(review => review.ProductId == productId && review.IsApproved)
            .OrderByDescending(review => review.CreatedAt)
            .Select(review => new ProductReviewViewModel
            {
                Name = review.Name,
                Rating = review.Rating,
                Comment = review.Comment,
                CreatedAt = review.CreatedAt
            })
            .ToListAsync();

        return new ProductReviewsViewModel { Reviews = reviews };
    }

    public async Task<ServiceResult> SubmitReviewAsync(string productSlug, ProductReviewFormViewModel model)
    {
        var product = await _db.Products
            .FirstOrDefaultAsync(entry => entry.Slug == productSlug && entry.IsActive);

        if (product is null)
        {
            return ServiceResult.Fail("That product could not be found.");
        }

        if (string.IsNullOrWhiteSpace(model.Name) || string.IsNullOrWhiteSpace(model.Comment))
        {
            return ServiceResult.Fail("Enter your name and a short review.");
        }

        if (model.Rating is < 1 or > 5)
        {
            return ServiceResult.Fail("Choose a rating between 1 and 5 stars.");
        }

        _db.ProductReviews.Add(new ProductReview
        {
            ProductId = product.Id,
            Name = model.Name.Trim(),
            Rating = model.Rating,
            Comment = model.Comment.Trim(),
            IsApproved = false,
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();

        return ServiceResult.Ok("Thanks — your review is waiting for approval and will appear shortly.");
    }

    public async Task<IReadOnlyList<AdminProductReviewViewModel>> GetReviewsForAdminAsync(bool? approved) =>
        await _db.ProductReviews
            .AsNoTracking()
            .Where(review => approved == null || review.IsApproved == approved)
            .OrderBy(review => review.IsApproved)
            .ThenByDescending(review => review.CreatedAt)
            .Select(review => new AdminProductReviewViewModel
            {
                Id = review.Id,
                ProductName = review.Product!.Name,
                ProductSlug = review.Product.Slug,
                Name = review.Name,
                Rating = review.Rating,
                Comment = review.Comment,
                IsApproved = review.IsApproved,
                CreatedAt = review.CreatedAt
            })
            .ToListAsync();

    public async Task<ServiceResult> SetReviewApprovedAsync(int id, bool isApproved)
    {
        var review = await _db.ProductReviews.FirstOrDefaultAsync(entry => entry.Id == id);

        if (review is null)
        {
            return ServiceResult.Fail("That review no longer exists.");
        }

        review.IsApproved = isApproved;
        await _db.SaveChangesAsync();

        return ServiceResult.Ok(isApproved
            ? "Review approved and published on the product page."
            : "Review hidden from the product page.");
    }

    public async Task<ServiceResult> DeleteReviewAsync(int id)
    {
        var review = await _db.ProductReviews.FirstOrDefaultAsync(entry => entry.Id == id);

        if (review is null)
        {
            return ServiceResult.Fail("That review no longer exists.");
        }

        _db.ProductReviews.Remove(review);
        await _db.SaveChangesAsync();

        return ServiceResult.Ok("Review deleted.");
    }

    private static void Apply(ContentEntry entry, ContentEntryFormViewModel model)
    {
        entry.Title = model.Kind == ContentKind.Testimonial
            ? (string.IsNullOrWhiteSpace(model.Author) ? "Customer" : model.Author.Trim())
            : model.Title.Trim();
        entry.Body = model.Body.Trim();
        entry.ImagePath = Trimmed(model.ImagePath);
        entry.Author = Trimmed(model.Author);
        entry.AuthorRole = Trimmed(model.AuthorRole);
        entry.Rating = Math.Clamp(model.Rating, 1, 5);
        entry.IsPublished = model.IsPublished;
        entry.SortOrder = model.SortOrder;
    }

    private static string? Validate(ContentEntryFormViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Body))
        {
            return "Enter the text shown on the website.";
        }

        if (model.Kind != ContentKind.Testimonial && string.IsNullOrWhiteSpace(model.Title))
        {
            return model.Kind == ContentKind.Faq
                ? "Enter the question."
                : "Enter a gallery title.";
        }

        if (model.Kind == ContentKind.Testimonial && string.IsNullOrWhiteSpace(model.Author))
        {
            return "Enter the customer name shown with the testimonial.";
        }

        return null;
    }

    private static string KindName(ContentKind kind) => kind switch
    {
        ContentKind.Gallery => "Gallery",
        ContentKind.Faq => "FAQ",
        _ => "Testimonial"
    };

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
