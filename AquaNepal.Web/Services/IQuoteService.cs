using AquaNepal.Web.Models.ViewModels.Quotes;

namespace AquaNepal.Web.Services;

public interface IQuoteService
{
    Task<QuoteConfirmationViewModel> SubmitAsync(QuoteFormViewModel model);

    Task<QuoteConfirmationViewModel?> GetConfirmationAsync(string referenceNumber);

    Task<QuoteListViewModel> SearchAsync(QuoteFilter filter);

    Task<QuoteDetailsViewModel?> GetDetailsAsync(int id);

    Task<ServiceResult> UpdateAsync(QuoteDetailsViewModel model);
}
