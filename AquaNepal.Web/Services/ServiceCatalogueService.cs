using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Services;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Services;

public class ServiceCatalogueService : IServiceCatalogueService
{
    private readonly ApplicationDbContext _db;

    public ServiceCatalogueService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<ServiceListViewModel> SearchAsync(string? query, bool includeInactive)
    {
        var services = _db.Services.AsNoTracking();

        if (!includeInactive)
        {
            services = services.Where(service => service.IsActive);
        }

        var term = query?.Trim();

        if (!string.IsNullOrWhiteSpace(term))
        {
            services = services.Where(service =>
                service.Name.Contains(term) ||
                service.Description.Contains(term) ||
                service.Slug.Contains(term));
        }

        var items = await services
            .OrderBy(service => service.Name)
            .Select(service => new ServiceListItemViewModel
            {
                Id = service.Id,
                Name = service.Name,
                Slug = service.Slug,
                Description = service.Description,
                BasePrice = service.BasePrice,
                DurationMinutes = service.DurationMinutes,
                Icon = service.Icon,
                IsActive = service.IsActive,
                AppointmentCount = service.Appointments.Count()
            })
            .ToListAsync();

        return new ServiceListViewModel
        {
            Services = items,
            Query = term,
            IncludeInactive = includeInactive,
            ActiveCount = await _db.Services.CountAsync(service => service.IsActive)
        };
    }

    public async Task<IReadOnlyList<ServiceOptionViewModel>> GetActiveOptionsAsync() =>
        await _db.Services
            .AsNoTracking()
            .Where(service => service.IsActive)
            .OrderBy(service => service.Name)
            .Select(service => new ServiceOptionViewModel(
                service.Id, service.Name, service.DurationMinutes, service.BasePrice, service.BookingPrompt))
            .ToListAsync();

    public async Task<ServiceFormViewModel?> GetForEditAsync(int id) =>
        await _db.Services
            .AsNoTracking()
            .Where(service => service.Id == id)
            .Select(service => new ServiceFormViewModel
            {
                Id = service.Id,
                Name = service.Name,
                Slug = service.Slug,
                Description = service.Description,
                BookingPrompt = service.BookingPrompt,
                BasePrice = service.BasePrice,
                DurationMinutes = service.DurationMinutes,
                Icon = service.Icon,
                IsActive = service.IsActive
            })
            .FirstOrDefaultAsync();

    public async Task<ServiceResult> CreateAsync(ServiceFormViewModel model)
    {
        var slug = model.Slug.Trim().ToLowerInvariant();

        if (await _db.Services.AnyAsync(service => service.Slug == slug))
        {
            return ServiceResult.Fail("Another service already uses this slug.");
        }

        var service = new Service
        {
            Name = model.Name.Trim(),
            Slug = slug,
            Description = model.Description.Trim(),
            BookingPrompt = Clean(model.BookingPrompt),
            BasePrice = model.BasePrice,
            DurationMinutes = model.DurationMinutes,
            Icon = string.IsNullOrWhiteSpace(model.Icon) ? "bi-droplet" : model.Icon.Trim(),
            IsActive = model.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _db.Services.Add(service);
        await _db.SaveChangesAsync();

        return ServiceResult.Ok($"{service.Name} was added to the service catalogue.");
    }

    public async Task<ServiceResult> UpdateAsync(ServiceFormViewModel model)
    {
        if (model.Id is null or <= 0)
        {
            return ServiceResult.Fail("That service could not be found.");
        }

        var service = await _db.Services.FirstOrDefaultAsync(entry => entry.Id == model.Id);

        if (service is null)
        {
            return ServiceResult.Fail("That service no longer exists.");
        }

        var slug = model.Slug.Trim().ToLowerInvariant();

        if (await _db.Services.AnyAsync(entry => entry.Slug == slug && entry.Id != service.Id))
        {
            return ServiceResult.Fail("Another service already uses this slug.");
        }

        service.Name = model.Name.Trim();
        service.Slug = slug;
        service.Description = model.Description.Trim();
        service.BookingPrompt = Clean(model.BookingPrompt);
        service.BasePrice = model.BasePrice;
        service.DurationMinutes = model.DurationMinutes;
        service.Icon = string.IsNullOrWhiteSpace(model.Icon) ? "bi-droplet" : model.Icon.Trim();
        service.IsActive = model.IsActive;
        service.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return ServiceResult.Ok($"{service.Name} was updated.");
    }

    public async Task<ServiceResult> SetActiveAsync(int id, bool isActive)
    {
        var service = await _db.Services.FirstOrDefaultAsync(entry => entry.Id == id);

        if (service is null)
        {
            return ServiceResult.Fail("That service no longer exists.");
        }

        if (service.IsActive == isActive)
        {
            return ServiceResult.Ok($"{service.Name} is already {(isActive ? "bookable" : "paused")}.");
        }

        service.IsActive = isActive;
        service.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return ServiceResult.Ok(isActive
            ? $"{service.Name} can be booked again."
            : $"{service.Name} was paused and no longer takes new bookings.");
    }

    /// <summary>Empty prompts fall back to the general sentence on the booking page.</summary>
    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
