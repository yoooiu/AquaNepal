namespace AquaNepal.Web.Models.ViewModels.Customers;

/// <summary>One row of the customer list.</summary>
public class CustomerListItemViewModel
{
    public int Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string? Email { get; init; }
    public string City { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }
}

/// <summary>The current page of customers plus everything the pager needs.</summary>
public class CustomerListViewModel
{
    public IReadOnlyList<CustomerListItemViewModel> Customers { get; init; } =
        Array.Empty<CustomerListItemViewModel>();

    public string? Query { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
    public int TotalCount { get; init; }

    public int TotalPages => PageSize <= 0
        ? 1
        : Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));

    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
}
