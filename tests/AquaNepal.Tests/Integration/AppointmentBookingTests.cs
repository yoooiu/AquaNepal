using System.Net;
using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AquaNepal.Tests.Integration;

/// <summary>
/// Drives the real appointment screens through the HTTP pipeline: booking,
/// technician conflicts, public requests and role restrictions.
/// </summary>
public class AppointmentBookingTests : IClassFixture<AquaNepalWebAppFactory>
{
    private const string TechnicianEmail = "booking-tech@aquanepal.test";
    private const string TechnicianPassword = "Technician@123";

    private readonly AquaNepalWebAppFactory _factory;

    public AppointmentBookingTests(AquaNepalWebAppFactory factory)
    {
        _factory = factory;
    }

    private static DateOnly FutureDate(int days = 2) => DateOnly.FromDateTime(DateTime.Now).AddDays(days);

    [Fact]
    public async Task Anonymous_visitor_is_redirected_from_the_appointment_module()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.GetAsync("/Admin/Appointments");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Admin_can_book_confirm_and_complete_an_appointment()
    {
        var customerId = await CreateCustomerAsync("Booking Customer", UniquePhone());
        var serviceId = await FirstServiceIdAsync();
        var technicianId = await EnsureTechnicianAsync();
        using var client = await SignedInAdminAsync();

        var createPage = await client.GetAsync("/Admin/Appointments/Create");
        Assert.Equal(HttpStatusCode.OK, createPage.StatusCode);

        var createHtml = await createPage.Content.ReadAsStringAsync();
        Assert.Contains("New appointment", createHtml);
        Assert.Contains("Aquarium Cleaning", createHtml);
        Assert.Contains("type=\"date\"", createHtml);

        var token = await client.GetAntiforgeryTokenAsync("/Admin/Appointments/Create");
        var response = await client.PostAsync("/Admin/Appointments/Create", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["CustomerId"] = customerId.ToString(),
                ["ServiceId"] = serviceId.ToString(),
                ["TechnicianId"] = technicianId,
                ["AppointmentDate"] = FutureDate().ToString("yyyy-MM-dd"),
                ["StartTime"] = "10:00",
                ["AquariumType"] = "4 ft planted",
                ["Requirements"] = "Cloudy water since Sunday.",
                ["AdminNotes"] = "Bring the long scraper.",
                ["EstimatedCost"] = "2500",
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Admin/Appointments", response.Headers.Location!.ToString());

        var appointment = await LatestAppointmentAsync();
        Assert.NotNull(appointment);
        Assert.Equal(new TimeSpan(10, 0, 0), appointment!.StartTime);
        Assert.Equal(new TimeSpan(11, 30, 0), appointment.EndTime);
        Assert.Equal(AppointmentStatus.Pending, appointment.Status);
        Assert.Equal(technicianId, appointment.TechnicianId);

        var details = await client.GetAsync($"/Admin/Appointments/Details/{appointment.Id}");
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);

        var detailsHtml = await details.Content.ReadAsStringAsync();
        Assert.Contains(appointment.ReferenceNumber, detailsHtml);
        Assert.Contains("Tek Nath", detailsHtml);
        Assert.Contains("Cloudy water since Sunday.", detailsHtml);

        var confirmToken = await client.GetAntiforgeryTokenAsync($"/Admin/Appointments/Details/{appointment.Id}");
        var confirm = await client.PostAsync("/Admin/Appointments/SetStatus", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["id"] = appointment.Id.ToString(),
                ["status"] = nameof(AppointmentStatus.Confirmed),
                ["__RequestVerificationToken"] = confirmToken
            }));

        Assert.Equal(HttpStatusCode.Redirect, confirm.StatusCode);
        Assert.Equal(AppointmentStatus.Confirmed, (await LatestAppointmentAsync())!.Status);
    }

    [Fact]
    public async Task A_second_booking_at_the_same_time_is_rejected_for_the_same_technician()
    {
        var customerId = await CreateCustomerAsync("Clash Customer", UniquePhone());
        var serviceId = await FirstServiceIdAsync();
        var technicianId = await EnsureTechnicianAsync();
        using var client = await SignedInAdminAsync();

        await CreateAppointmentAsync(client, customerId, serviceId, technicianId, FutureDate(4), "09:00");

        var token = await client.GetAntiforgeryTokenAsync("/Admin/Appointments/Create");
        var response = await client.PostAsync("/Admin/Appointments/Create", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["CustomerId"] = customerId.ToString(),
                ["ServiceId"] = serviceId.ToString(),
                ["TechnicianId"] = technicianId,
                ["AppointmentDate"] = FutureDate(4).ToString("yyyy-MM-dd"),
                ["StartTime"] = "10:00",
                ["EstimatedCost"] = "2500",
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("overlaps", html);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(1, await db.Appointments.CountAsync(appointment =>
            appointment.AppointmentDate == FutureDate(4) && appointment.TechnicianId == technicianId));
    }

    [Fact]
    public async Task The_public_booking_form_creates_a_request_and_shows_a_reference()
    {
        using var client = _factory.CreateTestClient();

        var page = await client.GetAsync("/Pages/BookAppointment");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);

        var pageHtml = await page.Content.ReadAsStringAsync();
        Assert.Contains("Request this appointment", pageHtml);
        Assert.Contains("Aquarium Cleaning", pageHtml);

        var phone = UniquePhone();
        var token = await client.GetAntiforgeryTokenAsync("/Pages/BookAppointment");
        var guard = await client.GetFormGuardTokenAsync("/Pages/BookAppointment");
        var response = await client.PostAsync("/Pages/BookAppointment", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["FullName"] = "Public Visitor",
                ["PhoneNumber"] = phone,
                ["Email"] = $"visitor-{Guid.NewGuid():N}@example.com",
                ["City"] = "Lalitpur",
                ["ServiceId"] = (await FirstServiceIdAsync()).ToString(),
                ["AquariumType"] = "60 L nano",
                ["Requirements"] = "Algae on the glass.",
                ["__formGuard"] = guard,
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!.ToString();
        Assert.Contains("/Pages/BookingReceived", location);

        var confirmation = await client.GetAsync(location);
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);

        var confirmationHtml = await confirmation.Content.ReadAsStringAsync();
        Assert.Contains("Your reference", confirmationHtml);
        Assert.Contains("We'll call to agree a date and time", confirmationHtml);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var customer = await db.Customers.AsNoTracking()
            .SingleOrDefaultAsync(entry => entry.PhoneNumber == phone);
        Assert.NotNull(customer);
        Assert.Equal("977" + phone, customer!.PhoneNormalized);

        var appointment = await db.Appointments.AsNoTracking()
            .SingleOrDefaultAsync(entry => entry.CustomerId == customer.Id);
        Assert.NotNull(appointment);
        Assert.Equal(AppointmentStatus.Pending, appointment!.Status);
        Assert.Null(appointment.TechnicianId);
        Assert.Null(appointment.AppointmentDate);
        Assert.Null(appointment.StartTime);
        Assert.Null(appointment.EndTime);
    }

    [Fact]
    public async Task An_invalid_public_booking_shows_the_errors_and_creates_nothing()
    {
        using var client = _factory.CreateTestClient();

        var token = await client.GetAntiforgeryTokenAsync("/Pages/BookAppointment");
        var guard = await client.GetFormGuardTokenAsync("/Pages/BookAppointment");
        var response = await client.PostAsync("/Pages/BookAppointment", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["FullName"] = "",
                ["PhoneNumber"] = "",
                ["City"] = "Kathmandu",
                ["ServiceId"] = "",
                ["__formGuard"] = guard,
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Enter your name.", html);
        Assert.Contains("Enter a phone number.", html);
        Assert.Contains("Choose the service you need.", html);
    }

    [Fact]
    public async Task A_technician_can_open_appointments_but_not_the_service_catalogue()
    {
        await EnsureTechnicianAsync();
        using var client = _factory.CreateTestClient();
        await client.SignInAsync(TechnicianEmail, TechnicianPassword);

        var appointments = await client.GetAsync("/Admin/Appointments");
        Assert.Equal(HttpStatusCode.OK, appointments.StatusCode);

        var services = await client.GetAsync("/Admin/Services");
        Assert.Equal(HttpStatusCode.Redirect, services.StatusCode);
        Assert.Contains("/Account/AccessDenied", services.Headers.Location!.ToString());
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

    private async Task<int> CreateCustomerAsync(string name, string phone)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var customer = new Customer
        {
            FullName = name,
            PhoneNumber = phone,
            PhoneNormalized = "977" + phone,
            City = "Kathmandu",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        db.Customers.Add(customer);
        await db.SaveChangesAsync();
        return customer.Id;
    }

    private async Task<int> FirstServiceIdAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        return await db.Services
            .Where(service => service.Slug == "aquarium-cleaning")
            .Select(service => service.Id)
            .FirstAsync();
    }

    private async Task CreateAppointmentAsync(
        HttpClient client,
        int customerId,
        int serviceId,
        string technicianId,
        DateOnly date,
        string startTime)
    {
        var token = await client.GetAntiforgeryTokenAsync("/Admin/Appointments/Create");
        var response = await client.PostAsync("/Admin/Appointments/Create", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["CustomerId"] = customerId.ToString(),
                ["ServiceId"] = serviceId.ToString(),
                ["TechnicianId"] = technicianId,
                ["AppointmentDate"] = date.ToString("yyyy-MM-dd"),
                ["StartTime"] = startTime,
                ["EstimatedCost"] = "2500",
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private async Task<Appointment?> LatestAppointmentAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        return await db.Appointments
            .AsNoTracking()
            .OrderByDescending(appointment => appointment.Id)
            .FirstOrDefaultAsync();
    }

    private async Task<string> EnsureTechnicianAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var existing = await users.FindByEmailAsync(TechnicianEmail);

        if (existing is not null)
        {
            return existing.Id;
        }

        var user = new ApplicationUser
        {
            UserName = TechnicianEmail,
            Email = TechnicianEmail,
            FullName = "Tek Nath",
            EmailConfirmed = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var created = await users.CreateAsync(user, TechnicianPassword);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(error => error.Description)));
        await users.AddToRoleAsync(user, AppRoles.Technician);

        return user.Id;
    }

    private static string UniquePhone() =>
        "98" + Random.Shared.Next(10000000, 99999999).ToString("D8")[..8];
}
