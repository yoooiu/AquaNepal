using System.Net;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace AquaNepal.Tests.Integration;

public class AuthorizationAndStaffTests : IClassFixture<AquaNepalWebAppFactory>
{
    private const string StaffEmail = "technician@aquanepal.test";
    private const string StaffPassword = "Technician@123";

    private readonly AquaNepalWebAppFactory _factory;

    public AuthorizationAndStaffTests(AquaNepalWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Non_admin_can_open_the_dashboard_but_not_staff_management()
    {
        await EnsureStaffUserAsync();
        using var client = _factory.CreateTestClient();

        var signIn = await client.SignInAsync(StaffEmail, StaffPassword);
        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);

        var dashboard = await client.GetAsync("/Admin/Dashboard");
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);

        var staffPage = await client.GetAsync("/Admin/Staff");
        Assert.Equal(HttpStatusCode.Redirect, staffPage.StatusCode);
        Assert.Contains("/Account/AccessDenied", staffPage.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Admin_can_create_a_staff_account_with_a_role()
    {
        var email = $"reception-{Guid.NewGuid():N}@aquanepal.test";

        using var client = _factory.CreateTestClient();
        var signIn = await client.SignInAsync(
            AquaNepalWebAppFactory.AdminEmail,
            AquaNepalWebAppFactory.AdminPassword);
        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);

        var token = await client.GetAntiforgeryTokenAsync("/Admin/Staff/Create");

        var response = await client.PostAsync("/Admin/Staff/Create", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["FullName"] = "Test Receptionist",
                ["Email"] = email,
                ["PhoneNumber"] = "9800000000",
                ["Role"] = AppRoles.Receptionist,
                ["Password"] = "Reception@123",
                ["ConfirmPassword"] = "Reception@123",
                ["IsActive"] = "true",
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Admin/Staff", response.Headers.Location!.ToString());

        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var created = await users.FindByEmailAsync(email);

        Assert.NotNull(created);
        Assert.True(created!.IsActive);
        Assert.True(await users.IsInRoleAsync(created, AppRoles.Receptionist));
    }

    [Fact]
    public async Task Staff_creation_is_rejected_for_invalid_input()
    {
        using var client = _factory.CreateTestClient();
        await client.SignInAsync(AquaNepalWebAppFactory.AdminEmail, AquaNepalWebAppFactory.AdminPassword);

        var token = await client.GetAntiforgeryTokenAsync("/Admin/Staff/Create");

        var response = await client.PostAsync("/Admin/Staff/Create", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["FullName"] = "",
                ["Email"] = "not-an-email",
                ["Role"] = "Wizard",
                ["Password"] = "short",
                ["ConfirmPassword"] = "different",
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Enter the staff member", html);
    }

    private async Task EnsureStaffUserAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        if (await users.FindByEmailAsync(StaffEmail) is not null)
        {
            return;
        }

        var user = new ApplicationUser
        {
            UserName = StaffEmail,
            Email = StaffEmail,
            FullName = "Test Technician",
            EmailConfirmed = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var created = await users.CreateAsync(user, StaffPassword);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(error => error.Description)));
        await users.AddToRoleAsync(user, AppRoles.Technician);
    }
}
