using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Services;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Services;

public class MaintenancePlanService : IMaintenancePlanService
{
    private readonly ApplicationDbContext _db;

    public MaintenancePlanService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<MaintenancePlanItemViewModel>> GetAllAsync() =>
        await _db.MaintenancePlans
            .AsNoTracking()
            .OrderBy(plan => plan.SortOrder)
            .ThenBy(plan => plan.Id)
            .Select(plan => new MaintenancePlanItemViewModel
            {
                Id = plan.Id,
                Frequency = plan.Frequency,
                Title = plan.Title,
                Description = plan.Description,
                PriceText = plan.PriceText,
                SortOrder = plan.SortOrder
            })
            .ToListAsync();

    public async Task<MaintenancePlanFormViewModel?> GetForEditAsync(int id) =>
        await _db.MaintenancePlans
            .AsNoTracking()
            .Where(plan => plan.Id == id)
            .Select(plan => new MaintenancePlanFormViewModel
            {
                Id = plan.Id,
                Frequency = plan.Frequency,
                Title = plan.Title,
                Description = plan.Description,
                PriceText = plan.PriceText,
                SortOrder = plan.SortOrder
            })
            .FirstOrDefaultAsync();

    public async Task<ServiceResult> CreateAsync(MaintenancePlanFormViewModel model)
    {
        var plan = new MaintenancePlan
        {
            Frequency = model.Frequency.Trim(),
            Title = model.Title.Trim(),
            Description = model.Description.Trim(),
            PriceText = model.PriceText.Trim(),
            SortOrder = model.SortOrder,
            CreatedAt = DateTime.UtcNow
        };

        _db.MaintenancePlans.Add(plan);
        await _db.SaveChangesAsync();

        return ServiceResult.Ok($"{plan.Title} was added to the maintenance plans.");
    }

    public async Task<ServiceResult> UpdateAsync(MaintenancePlanFormViewModel model)
    {
        if (model.Id is null or <= 0)
        {
            return ServiceResult.Fail("That maintenance plan could not be found.");
        }

        var plan = await _db.MaintenancePlans.FirstOrDefaultAsync(entry => entry.Id == model.Id);

        if (plan is null)
        {
            return ServiceResult.Fail("That maintenance plan no longer exists.");
        }

        plan.Frequency = model.Frequency.Trim();
        plan.Title = model.Title.Trim();
        plan.Description = model.Description.Trim();
        plan.PriceText = model.PriceText.Trim();
        plan.SortOrder = model.SortOrder;
        plan.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return ServiceResult.Ok($"{plan.Title} was updated.");
    }

    public async Task<ServiceResult> DeleteAsync(int id)
    {
        var plan = await _db.MaintenancePlans.FirstOrDefaultAsync(entry => entry.Id == id);

        if (plan is null)
        {
            return ServiceResult.Fail("That maintenance plan no longer exists.");
        }

        _db.MaintenancePlans.Remove(plan);
        await _db.SaveChangesAsync();

        return ServiceResult.Ok($"{plan.Title} was removed from the maintenance plans.");
    }
}
