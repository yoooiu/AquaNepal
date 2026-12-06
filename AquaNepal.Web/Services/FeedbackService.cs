using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels;
using AquaNepal.Web.Models.ViewModels.Feedback;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Services;

public class FeedbackService : IFeedbackService
{
    private readonly ApplicationDbContext _db;

    public FeedbackService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<ServiceResult> SubmitAsync(FeedbackFormViewModel model)
    {
        if (model.Rating is < 1 or > 5)
        {
            return ServiceResult.Fail("Choose a rating between 1 and 5 stars.");
        }

        var feedback = new Feedback
        {
            FullName = model.FullName.Trim(),
            PhoneNumber = model.PhoneNumber.Trim(),
            Email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim(),
            Rating = model.Rating,
            Message = model.Message.Trim(),
            IsPublished = false,
            CreatedAt = DateTime.UtcNow
        };

        _db.Feedback.Add(feedback);
        await _db.SaveChangesAsync();

        return ServiceResult.Ok(
            "Thank you — your feedback has reached the AquariaNepal team. We read every message and publish a selection on our home page.");
    }

    public async Task<FeedbackListViewModel> SearchAsync(FeedbackFilter filter)
    {
        var feedback = _db.Feedback.AsNoTracking();

        if (filter.Published is { } published)
        {
            feedback = feedback.Where(entry => entry.IsPublished == published);
        }

        var term = filter.Query?.Trim();

        if (!string.IsNullOrWhiteSpace(term))
        {
            feedback = feedback.Where(entry =>
                entry.FullName.Contains(term) ||
                entry.PhoneNumber.Contains(term) ||
                entry.Message.Contains(term));
        }

        var items = await feedback
            .OrderByDescending(entry => entry.CreatedAt)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(entry => new FeedbackListItemViewModel
            {
                Id = entry.Id,
                FullName = entry.FullName,
                PhoneNumber = entry.PhoneNumber,
                Email = entry.Email,
                Rating = entry.Rating,
                Message = entry.Message,
                IsPublished = entry.IsPublished,
                CreatedAt = entry.CreatedAt,
                PublishedAt = entry.PublishedAt
            })
            .ToListAsync();

        return new FeedbackListViewModel
        {
            Feedback = items,
            Filter = filter,
            TotalCount = await feedback.CountAsync(),
            PublishedCount = await _db.Feedback.CountAsync(entry => entry.IsPublished),
            PendingCount = await _db.Feedback.CountAsync(entry => !entry.IsPublished)
        };
    }

    public async Task<ServiceResult> SetPublishedAsync(int id, bool isPublished)
    {
        var feedback = await _db.Feedback.FirstOrDefaultAsync(entry => entry.Id == id);

        if (feedback is null)
        {
            return ServiceResult.Fail("That feedback no longer exists.");
        }

        if (feedback.IsPublished == isPublished)
        {
            return ServiceResult.Ok($"The feedback from {feedback.FullName} is already " +
                                    $"{(isPublished ? "published" : "unpublished")}.");
        }

        feedback.IsPublished = isPublished;
        feedback.PublishedAt = isPublished ? DateTime.UtcNow : null;
        await _db.SaveChangesAsync();

        return ServiceResult.Ok(isPublished
            ? $"The feedback from {feedback.FullName} now appears on the home page."
            : $"The feedback from {feedback.FullName} was removed from the home page.");
    }

    public async Task<IReadOnlyList<TestimonialViewModel>> GetPublishedTestimonialsAsync(int limit = 3) =>
        await _db.Feedback
            .AsNoTracking()
            .Where(entry => entry.IsPublished)
            .OrderByDescending(entry => entry.PublishedAt)
            .ThenByDescending(entry => entry.CreatedAt)
            .Take(limit)
            .Select(entry => new TestimonialViewModel(
                entry.Message, entry.FullName, "Verified customer", entry.Rating))
            .ToListAsync();
}
