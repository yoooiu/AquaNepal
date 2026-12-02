using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Customers;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Services;

public class CustomerService : ICustomerService
{
    public const int DefaultPageSize = 10;
    private const int MaxPageSize = 100;

    private readonly ApplicationDbContext _db;

    public CustomerService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<CustomerListViewModel> SearchAsync(string? query, int page, int pageSize = DefaultPageSize)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var customers = _db.Customers.AsNoTracking();
        var term = query?.Trim();

        if (!string.IsNullOrWhiteSpace(term))
        {
            // A phone number typed in any format should find the customer, so a
            // searchable number is compared in its normalised form as well.
            var phoneKey = PhoneNumberNormalizer.TryNormalize(term, out var normalizedPhone, out _)
                ? normalizedPhone.Comparison
                : null;

            customers = customers.Where(customer =>
                customer.FullName.Contains(term) ||
                customer.PhoneNumber.Contains(term) ||
                (phoneKey != null && customer.PhoneNormalized.Contains(phoneKey)) ||
                customer.City.Contains(term) ||
                (customer.Email != null && customer.Email.Contains(term)));
        }

        var totalCount = await customers.CountAsync();

        // Page past the end (for example after a search narrows the list) still
        // renders an empty page instead of failing.
        var items = await customers
            .OrderBy(customer => customer.FullName)
            .ThenBy(customer => customer.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(customer => new CustomerListItemViewModel
            {
                Id = customer.Id,
                FullName = customer.FullName,
                PhoneNumber = customer.PhoneNumber,
                Email = customer.Email,
                City = customer.City,
                IsActive = customer.IsActive,
                CreatedAt = customer.CreatedAt
            })
            .ToListAsync();

        return new CustomerListViewModel
        {
            Customers = items,
            Query = term,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<CustomerProfileViewModel?> GetProfileAsync(int id)
    {
        if (id <= 0)
        {
            return null;
        }

        return await _db.Customers
            .AsNoTracking()
            .Where(customer => customer.Id == id)
            .Select(customer => new CustomerProfileViewModel
            {
                Id = customer.Id,
                FullName = customer.FullName,
                PhoneNumber = customer.PhoneNumber,
                Email = customer.Email,
                Address = customer.Address,
                City = customer.City,
                Notes = customer.Notes,
                IsActive = customer.IsActive,
                CreatedAt = customer.CreatedAt,
                UpdatedAt = customer.UpdatedAt
            })
            .FirstOrDefaultAsync();
    }

    public async Task<CustomerFormViewModel?> GetForEditAsync(int id)
    {
        return await _db.Customers
            .AsNoTracking()
            .Where(customer => customer.Id == id)
            .Select(customer => new CustomerFormViewModel
            {
                Id = customer.Id,
                FullName = customer.FullName,
                PhoneNumber = customer.PhoneNumber,
                Email = customer.Email,
                Address = customer.Address,
                City = customer.City,
                Notes = customer.Notes,
                IsActive = customer.IsActive
            })
            .FirstOrDefaultAsync();
    }

    public async Task<ServiceResult> CreateAsync(CustomerFormViewModel model)
    {
        if (!PhoneNumberNormalizer.TryNormalize(model.PhoneNumber, out var phone, out var phoneError))
        {
            return ServiceResult.Fail(phoneError);
        }

        if (await _db.Customers.AnyAsync(customer => customer.PhoneNormalized == phone.Comparison))
        {
            return ServiceResult.Fail("A customer with this phone number already exists.");
        }

        var customer = new Customer
        {
            FullName = model.FullName.Trim(),
            PhoneNumber = phone.Display,
            PhoneNormalized = phone.Comparison,
            Email = Trimmed(model.Email),
            Address = Trimmed(model.Address),
            City = model.City.Trim(),
            Notes = Trimmed(model.Notes),
            IsActive = model.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _db.Customers.Add(customer);
        await _db.SaveChangesAsync();

        return ServiceResult.Ok($"{customer.FullName} was added to the customer list.");
    }

    public async Task<ServiceResult> UpdateAsync(CustomerFormViewModel model)
    {
        if (model.Id is null or <= 0)
        {
            return ServiceResult.Fail("That customer could not be found.");
        }

        var customer = await _db.Customers.FirstOrDefaultAsync(entry => entry.Id == model.Id);

        if (customer is null)
        {
            return ServiceResult.Fail("That customer no longer exists.");
        }

        if (!PhoneNumberNormalizer.TryNormalize(model.PhoneNumber, out var phone, out var phoneError))
        {
            return ServiceResult.Fail(phoneError);
        }

        if (await _db.Customers.AnyAsync(entry => entry.PhoneNormalized == phone.Comparison && entry.Id != customer.Id))
        {
            return ServiceResult.Fail("Another customer already uses this phone number.");
        }

        customer.FullName = model.FullName.Trim();
        customer.PhoneNumber = phone.Display;
        customer.PhoneNormalized = phone.Comparison;
        customer.Email = Trimmed(model.Email);
        customer.Address = Trimmed(model.Address);
        customer.City = model.City.Trim();
        customer.Notes = Trimmed(model.Notes);
        customer.IsActive = model.IsActive;
        customer.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return ServiceResult.Ok($"{customer.FullName}'s details were updated.");
    }

    public async Task<ServiceResult> SetActiveAsync(int id, bool isActive)
    {
        var customer = await _db.Customers.FirstOrDefaultAsync(entry => entry.Id == id);

        if (customer is null)
        {
            return ServiceResult.Fail("That customer no longer exists.");
        }

        if (customer.IsActive == isActive)
        {
            return ServiceResult.Ok($"{customer.FullName} is already {(isActive ? "active" : "inactive")}.");
        }

        customer.IsActive = isActive;
        customer.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return ServiceResult.Ok(isActive
            ? $"{customer.FullName} is active again."
            : $"{customer.FullName} was marked as inactive.");
    }

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
