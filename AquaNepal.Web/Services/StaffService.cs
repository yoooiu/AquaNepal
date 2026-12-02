using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Staff;
using AquaNepal.Web.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Services;

public class StaffService : IStaffService
{
    private readonly UserManager<ApplicationUser> _userManager;

    public StaffService(UserManager<ApplicationUser> userManager)
    {
        _userManager = userManager;
    }

    public async Task<IReadOnlyList<StaffUserViewModel>> GetAllAsync()
    {
        var users = await _userManager.Users
            .AsNoTracking()
            .OrderBy(user => user.FullName)
            .ToListAsync();

        var rows = new List<StaffUserViewModel>(users.Count);

        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);
            rows.Add(MapToRow(user, roles));
        }

        return rows;
    }

    public async Task<StaffUserViewModel?> GetByIdAsync(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        var user = await _userManager.FindByIdAsync(id);

        if (user is null)
        {
            return null;
        }

        var roles = await _userManager.GetRolesAsync(user);
        return MapToRow(user, roles);
    }

    public async Task<ServiceResult> CreateAsync(CreateStaffViewModel model)
    {
        var email = model.Email.Trim();

        if (!AppRoles.All.Contains(model.Role))
        {
            return ServiceResult.Fail("Choose one of the available roles.");
        }

        if (await _userManager.FindByEmailAsync(email) is not null)
        {
            return ServiceResult.Fail("A staff account with this email already exists.");
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = model.FullName.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(model.PhoneNumber) ? null : model.PhoneNumber.Trim(),
            EmailConfirmed = true,
            IsActive = model.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        var created = await _userManager.CreateAsync(user, model.Password);

        if (!created.Succeeded)
        {
            return ServiceResult.Fail(created.Errors.Select(error => error.Description));
        }

        var roleResult = await _userManager.AddToRoleAsync(user, model.Role);

        if (!roleResult.Succeeded)
        {
            // Do not leave a half-created account behind.
            await _userManager.DeleteAsync(user);
            return ServiceResult.Fail(roleResult.Errors.Select(error => error.Description));
        }

        return ServiceResult.Ok($"Staff account for {user.FullName} created.");
    }

    public async Task<ServiceResult> UpdateAsync(EditStaffViewModel model)
    {
        var user = await _userManager.FindByIdAsync(model.Id);

        if (user is null)
        {
            return ServiceResult.Fail("That staff account no longer exists.");
        }

        if (!AppRoles.All.Contains(model.Role))
        {
            return ServiceResult.Fail("Choose one of the available roles.");
        }

        var email = model.Email.Trim();
        var userWithEmail = await _userManager.FindByEmailAsync(email);

        if (userWithEmail is not null && userWithEmail.Id != user.Id)
        {
            return ServiceResult.Fail("Another staff account already uses this email.");
        }

        user.FullName = model.FullName.Trim();
        user.Email = email;
        user.UserName = email;
        user.PhoneNumber = string.IsNullOrWhiteSpace(model.PhoneNumber) ? null : model.PhoneNumber.Trim();
        user.IsActive = model.IsActive;

        var updated = await _userManager.UpdateAsync(user);

        if (!updated.Succeeded)
        {
            return ServiceResult.Fail(updated.Errors.Select(error => error.Description));
        }

        var currentRoles = await _userManager.GetRolesAsync(user);

        if (!currentRoles.Contains(model.Role))
        {
            await _userManager.RemoveFromRolesAsync(user, currentRoles);
            await _userManager.AddToRoleAsync(user, model.Role);
        }

        if (!string.IsNullOrWhiteSpace(model.NewPassword))
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var reset = await _userManager.ResetPasswordAsync(user, token, model.NewPassword);

            if (!reset.Succeeded)
            {
                return ServiceResult.Fail(reset.Errors.Select(error => error.Description));
            }
        }

        // A changed role or password must invalidate existing sessions.
        await _userManager.UpdateSecurityStampAsync(user);

        return ServiceResult.Ok($"Staff account for {user.FullName} updated.");
    }

    public async Task<ServiceResult> SetActiveAsync(string id, bool isActive)
    {
        var user = await _userManager.FindByIdAsync(id);

        if (user is null)
        {
            return ServiceResult.Fail("That staff account no longer exists.");
        }

        user.IsActive = isActive;
        var result = await _userManager.UpdateAsync(user);

        if (!result.Succeeded)
        {
            return ServiceResult.Fail(result.Errors.Select(error => error.Description));
        }

        return ServiceResult.Ok(isActive
            ? $"{user.FullName}'s account is active again."
            : $"{user.FullName}'s account has been deactivated.");
    }

    private static StaffUserViewModel MapToRow(ApplicationUser user, IEnumerable<string> roles) => new()
    {
        Id = user.Id,
        FullName = user.FullName,
        Email = user.Email ?? string.Empty,
        PhoneNumber = user.PhoneNumber,
        Role = string.Join(", ", roles),
        IsActive = user.IsActive,
        CreatedAt = user.CreatedAt
    };
}
