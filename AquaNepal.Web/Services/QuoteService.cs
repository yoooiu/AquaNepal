using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Quotes;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Services;

public class QuoteService : IQuoteService
{
    private readonly ApplicationDbContext _db;

    public QuoteService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<QuoteConfirmationViewModel> SubmitAsync(QuoteFormViewModel model)
    {
        PhoneNumberNormalizer.TryNormalize(model.PhoneNumber, out var phone, out _);

        var quote = new QuoteRequest
        {
            ReferenceNumber = await GenerateReferenceAsync(),
            FullName = model.FullName.Trim(),
            PhoneNumber = phone.Display,
            Email = Trimmed(model.Email),
            City = model.City.Trim(),
            ProjectType = Trimmed(model.ProjectType),
            Dimensions = Trimmed(model.Dimensions),
            BudgetRange = Trimmed(model.BudgetRange),
            SiteVisit = model.SiteVisit,
            Details = model.Details.Trim(),
            Status = QuoteStatus.New,
            CreatedAt = DateTime.UtcNow
        };

        _db.QuoteRequests.Add(quote);
        await _db.SaveChangesAsync();

        return new QuoteConfirmationViewModel
        {
            ReferenceNumber = quote.ReferenceNumber,
            FullName = quote.FullName,
            City = quote.City,
            SiteVisit = quote.SiteVisit
        };
    }

    public async Task<QuoteConfirmationViewModel?> GetConfirmationAsync(string referenceNumber) =>
        await _db.QuoteRequests
            .AsNoTracking()
            .Where(quote => quote.ReferenceNumber == referenceNumber)
            .Select(quote => new QuoteConfirmationViewModel
            {
                ReferenceNumber = quote.ReferenceNumber,
                FullName = quote.FullName,
                City = quote.City,
                SiteVisit = quote.SiteVisit
            })
            .FirstOrDefaultAsync();

    public async Task<QuoteListViewModel> SearchAsync(QuoteFilter filter)
    {
        var quotes = _db.QuoteRequests.AsNoTracking();

        if (filter.Status is not null)
        {
            quotes = quotes.Where(quote => quote.Status == filter.Status);
        }

        var term = filter.Query?.Trim();

        if (!string.IsNullOrWhiteSpace(term))
        {
            quotes = quotes.Where(quote =>
                quote.ReferenceNumber.Contains(term) ||
                quote.FullName.Contains(term) ||
                quote.PhoneNumber.Contains(term) ||
                quote.City.Contains(term));
        }

        return new QuoteListViewModel
        {
            Quotes = await quotes
                .OrderByDescending(quote => quote.CreatedAt)
                .Take(200)
                .ToListAsync(),
            Filter = new QuoteFilter { Query = term, Status = filter.Status },
            NewCount = await _db.QuoteRequests.CountAsync(quote => quote.Status == QuoteStatus.New)
        };
    }

    public async Task<QuoteDetailsViewModel?> GetDetailsAsync(int id)
    {
        var quote = await _db.QuoteRequests.AsNoTracking().FirstOrDefaultAsync(entry => entry.Id == id);

        return quote is null
            ? null
            : new QuoteDetailsViewModel
            {
                Quote = quote,
                Status = quote.Status,
                AdminNotes = quote.AdminNotes
            };
    }

    public async Task<ServiceResult> UpdateAsync(QuoteDetailsViewModel model)
    {
        var quote = await _db.QuoteRequests.FirstOrDefaultAsync(entry => entry.Id == model.Quote.Id);

        if (quote is null)
        {
            return ServiceResult.Fail("That quote request no longer exists.");
        }

        quote.Status = model.Status;
        quote.AdminNotes = Trimmed(model.AdminNotes);
        quote.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return ServiceResult.Ok(
            $"Quote {quote.ReferenceNumber} is now {QuoteStatusRules.Label(quote.Status).ToLowerInvariant()}.");
    }

    private async Task<string> GenerateReferenceAsync()
    {
        var date = DateOnly.FromDateTime(DateTime.Now);

        for (var attempt = 0; attempt < 8; attempt++)
        {
            var suffix = Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
            var reference = $"CQ-{date:yyyyMMdd}-{suffix}";

            if (!await _db.QuoteRequests.AnyAsync(quote => quote.ReferenceNumber == reference))
            {
                return reference;
            }
        }

        return $"CQ-{date:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..10].ToUpperInvariant()}";
    }

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
