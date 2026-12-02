using System.Net;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AquaNepal.Tests.Integration;

/// <summary>
/// Drives the real customer screens through the HTTP pipeline: list, search,
/// create, profile, edit and deactivate, plus the role restrictions.
/// </summary>
public class CustomerManagementTests : IClassFixture<AquaNepalWebAppFactory>
{
    private const string TechnicianEmail = "customer-tech@aquanepal.test";
    private const string TechnicianPassword = "Technician@123";

    private readonly AquaNepalWebAppFactory _factory;

    public CustomerManagementTests(AquaNepalWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Anonymous_visitor_is_redirected_to_the_login_page()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.GetAsync("/Admin/Customers");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Admin_can_create_a_customer_and_open_their_profile()
    {
        var phone = UniquePhone();
        using var client = await SignedInAdminAsync();

        var token = await client.GetAntiforgeryTokenAsync("/Admin/Customers/Create");

        var response = await client.PostAsync("/Admin/Customers/Create", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["FullName"] = "Kiran Tamang",
                ["PhoneNumber"] = phone,
                ["Email"] = $"kiran-{Guid.NewGuid():N}@aquanepal.test",
                ["Address"] = "Koteshwor",
                ["City"] = "Kathmandu",
                ["Notes"] = "Wants a 3ft planted tank.",
                ["IsActive"] = "true",
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Admin/Customers", response.Headers.Location!.ToString());

        var customer = await FindByPhoneAsync(phone);
        Assert.NotNull(customer);
        Assert.Equal("Kiran Tamang", customer!.FullName);
        Assert.Equal("Koteshwor", customer.Address);
        Assert.True(customer.IsActive);

        var profile = await client.GetAsync($"/Admin/Customers/Details/{customer.Id}");
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);

        var html = await profile.Content.ReadAsStringAsync();
        Assert.Contains("Kiran Tamang", html);
        Assert.Contains(phone, html);
        Assert.Contains("Koteshwor", html);
        Assert.Contains("Wants a 3ft planted tank.", html);
    }

    [Fact]
    public async Task The_list_page_shows_created_customers_and_filters_by_search()
    {
        var phone = UniquePhone();
        using var client = await SignedInAdminAsync();

        await CreateCustomerAsync(client, "Searchable Customer", phone);

        var list = await client.GetAsync("/Admin/Customers");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var listHtml = await list.Content.ReadAsStringAsync();
        Assert.Contains("Searchable Customer", listHtml);

        var search = await client.GetAsync($"/Admin/Customers?q={phone}");
        Assert.Equal(HttpStatusCode.OK, search.StatusCode);
        var searchHtml = await search.Content.ReadAsStringAsync();
        Assert.Contains("Searchable Customer", searchHtml);

        var noMatch = await client.GetAsync("/Admin/Customers?q=zzz-no-such-customer");
        Assert.Equal(HttpStatusCode.OK, noMatch.StatusCode);
        var noMatchHtml = await noMatch.Content.ReadAsStringAsync();
        Assert.Contains("No customers match that search", noMatchHtml);
        Assert.DoesNotContain("Searchable Customer", noMatchHtml);
    }

    [Fact]
    public async Task Creating_a_customer_with_an_existing_phone_number_is_rejected()
    {
        var phone = UniquePhone();
        using var client = await SignedInAdminAsync();

        await CreateCustomerAsync(client, "First Owner", phone);

        var token = await client.GetAntiforgeryTokenAsync("/Admin/Customers/Create");
        var response = await client.PostAsync("/Admin/Customers/Create", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["FullName"] = "Second Owner",
                ["PhoneNumber"] = phone,
                ["City"] = "Kathmandu",
                ["IsActive"] = "true",
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("A customer with this phone number already exists", html);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AquaNepal.Web.Data.ApplicationDbContext>();
        Assert.Equal(1, await db.Customers.CountAsync(customer => customer.PhoneNumber == phone));
    }

    [Fact]
    public async Task The_same_number_in_another_format_is_rejected_over_http()
    {
        var phone = UniquePhone();
        using var client = await SignedInAdminAsync();

        await CreateCustomerAsync(client, "Format Owner", phone);

        // 9800000001 -> "+977 98-0000-0001"
        var variant = $"+977 {phone[..2]}-{phone[2..6]}-{phone[6..]}";

        var token = await client.GetAntiforgeryTokenAsync("/Admin/Customers/Create");
        var response = await client.PostAsync("/Admin/Customers/Create", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["FullName"] = "Format Copy",
                ["PhoneNumber"] = variant,
                ["City"] = "Kathmandu",
                ["IsActive"] = "true",
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("A customer with this phone number already exists", html);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AquaNepal.Web.Data.ApplicationDbContext>();
        Assert.Equal(1, await db.Customers.CountAsync(customer => customer.PhoneNormalized == "977" + phone));
    }

    [Fact]
    public async Task An_invalid_customer_form_is_shown_again_with_validation_messages()
    {
        using var client = await SignedInAdminAsync();

        var token = await client.GetAntiforgeryTokenAsync("/Admin/Customers/Create");
        var response = await client.PostAsync("/Admin/Customers/Create", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["FullName"] = "",
                ["PhoneNumber"] = "",
                ["Email"] = "not-an-email",
                ["City"] = "",
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Enter the customer&#x27;s name.", html);
        Assert.Contains("Enter a phone number.", html);
        Assert.Contains("Enter a valid email address.", html);
    }

    [Fact]
    public async Task Admin_can_edit_a_customer_and_mark_them_inactive()
    {
        var phone = UniquePhone();
        using var client = await SignedInAdminAsync();

        await CreateCustomerAsync(client, "Editable Customer", phone);
        var customer = await FindByPhoneAsync(phone);

        var editToken = await client.GetAntiforgeryTokenAsync($"/Admin/Customers/Edit/{customer!.Id}");
        var edit = await client.PostAsync("/Admin/Customers/Edit", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["Id"] = customer.Id.ToString(),
                ["FullName"] = "Edited Customer",
                ["PhoneNumber"] = phone,
                ["Email"] = "edited@aquanepal.test",
                ["Address"] = "Patan",
                ["City"] = "Lalitpur",
                ["Notes"] = "Moved house.",
                ["IsActive"] = "true",
                ["__RequestVerificationToken"] = editToken
            }));

        Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);
        Assert.Contains($"/Admin/Customers/Details/{customer.Id}", edit.Headers.Location!.ToString());

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AquaNepal.Web.Data.ApplicationDbContext>();
            var updated = await db.Customers.SingleAsync(entry => entry.Id == customer.Id);
            Assert.Equal("Edited Customer", updated.FullName);
            Assert.Equal("Lalitpur", updated.City);
            Assert.Equal("Moved house.", updated.Notes);
            Assert.NotNull(updated.UpdatedAt);
        }

        var profileToken = await client.GetAntiforgeryTokenAsync($"/Admin/Customers/Details/{customer.Id}");
        var deactivate = await client.PostAsync("/Admin/Customers/SetActive", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["id"] = customer.Id.ToString(),
                ["isActive"] = "false",
                ["__RequestVerificationToken"] = profileToken
            }));

        Assert.Equal(HttpStatusCode.Redirect, deactivate.StatusCode);

        var profile = await client.GetAsync($"/Admin/Customers/Details/{customer.Id}");
        var html = await profile.Content.ReadAsStringAsync();
        Assert.Contains("Inactive", html);
    }

    [Fact]
    public async Task A_technician_cannot_open_the_customer_module()
    {
        await EnsureTechnicianAsync();
        using var client = _factory.CreateTestClient();

        var signIn = await client.SignInAsync(TechnicianEmail, TechnicianPassword);
        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);

        var list = await client.GetAsync("/Admin/Customers");
        Assert.Equal(HttpStatusCode.Redirect, list.StatusCode);
        Assert.Contains("/Account/AccessDenied", list.Headers.Location!.ToString());
    }

    [Fact]
    public async Task A_manager_can_open_the_customer_module()
    {
        const string managerEmail = "customer-manager@aquanepal.test";
        const string managerPassword = "Manager@12345";
        await EnsureUserAsync(managerEmail, managerPassword, "Test Manager", AppRoles.Manager);

        using var client = _factory.CreateTestClient();
        await client.SignInAsync(managerEmail, managerPassword);

        var list = await client.GetAsync("/Admin/Customers");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
    }

    private async Task<HttpClient> SignedInAdminAsync()
    {
        var client = _factory.CreateTestClient();
        var signIn = await client.SignInAsync(
            AquaNepalWebAppFactory.AdminEmail,
            AquaNepalWebAppFactory.AdminPassword);

        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);
        return client;
    }

    private static async Task CreateCustomerAsync(HttpClient client, string name, string phone)
    {
        var token = await client.GetAntiforgeryTokenAsync("/Admin/Customers/Create");

        var response = await client.PostAsync("/Admin/Customers/Create", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["FullName"] = name,
                ["PhoneNumber"] = phone,
                ["City"] = "Kathmandu",
                ["IsActive"] = "true",
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private async Task<Customer?> FindByPhoneAsync(string phone)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AquaNepal.Web.Data.ApplicationDbContext>();
        return await db.Customers.AsNoTracking().FirstOrDefaultAsync(customer => customer.PhoneNumber == phone);
    }

    private static string UniquePhone() =>
        "98" + Random.Shared.Next(10000000, 99999999).ToString("D8")[..8];

    private Task EnsureTechnicianAsync() =>
        EnsureUserAsync(TechnicianEmail, TechnicianPassword, "Test Technician", AppRoles.Technician);

    private async Task EnsureUserAsync(string email, string password, string fullName, string role)
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        if (await users.FindByEmailAsync(email) is not null)
        {
            return;
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = fullName,
            EmailConfirmed = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var created = await users.CreateAsync(user, password);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(error => error.Description)));
        await users.AddToRoleAsync(user, role);
    }
}
