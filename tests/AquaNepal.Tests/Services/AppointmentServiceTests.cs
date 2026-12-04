using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Appointments;
using AquaNepal.Web.Security;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Tests.Services;

/// <summary>
/// Booking rules against a throwaway SQLite database: slot conflicts, status
/// changes, the past-date rule and public requests that reuse a customer.
/// </summary>
public class AppointmentServiceTests
{
    private const string TechnicianId = "tech-1";
    private const string OtherTechnicianId = "tech-2";

    private static DateOnly Tomorrow => DateOnly.FromDateTime(DateTime.Now).AddDays(1);

    [Fact]
    public async Task Create_calculates_the_end_time_from_the_service_duration()
    {
        using var fixture = await Fixture.CreateAsync();

        var result = await fixture.Service.CreateAsync(fixture.NewForm(
            fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(10, 0).ToTimeSpan()));

        Assert.True(result.Succeeded, result.Message);

        var appointment = await fixture.Db.Appointments.SingleAsync();
        Assert.Equal(10, appointment.StartTime!.Value.Hours);
        Assert.Equal(new TimeSpan(11, 30, 0), appointment.EndTime);
        Assert.Equal(AppointmentStatus.Pending, appointment.Status);
        Assert.Equal(2500m, appointment.EstimatedCost);
        Assert.StartsWith("AN-", appointment.ReferenceNumber);
        Assert.Null(appointment.TechnicianId);
    }

    [Fact]
    public async Task Create_rejects_an_overlapping_slot_for_the_same_technician()
    {
        using var fixture = await Fixture.CreateAsync();

        var first = await fixture.Service.CreateAsync(fixture.NewForm(
            fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(10, 0).ToTimeSpan(), TechnicianId));
        Assert.True(first.Succeeded, first.Message);

        var second = await fixture.Service.CreateAsync(fixture.NewForm(
            fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(11, 0).ToTimeSpan(), TechnicianId));

        Assert.False(second.Succeeded);
        Assert.Contains("overlaps", second.Message);
        Assert.Equal(1, await fixture.Db.Appointments.CountAsync());
    }

    [Fact]
    public async Task Create_allows_a_back_to_back_appointment()
    {
        using var fixture = await Fixture.CreateAsync();

        var first = await fixture.Service.CreateAsync(fixture.NewForm(
            fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(10, 0).ToTimeSpan(), TechnicianId));
        Assert.True(first.Succeeded, first.Message);

        // The cleaning lasts 90 minutes, so 11:30 is free.
        var second = await fixture.Service.CreateAsync(fixture.NewForm(
            fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(11, 30).ToTimeSpan(), TechnicianId));

        Assert.True(second.Succeeded, second.Message);
        Assert.Equal(2, await fixture.Db.Appointments.CountAsync());
    }

    [Fact]
    public async Task Create_allows_the_same_time_for_a_different_technician()
    {
        using var fixture = await Fixture.CreateAsync();

        await fixture.Service.CreateAsync(fixture.NewForm(
            fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(10, 0).ToTimeSpan(), TechnicianId));

        var second = await fixture.Service.CreateAsync(fixture.NewForm(
            fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(10, 0).ToTimeSpan(), OtherTechnicianId));

        Assert.True(second.Succeeded, second.Message);
        Assert.Equal(2, await fixture.Db.Appointments.CountAsync());
    }

    [Fact]
    public async Task Create_allows_a_slot_that_overlaps_a_cancelled_appointment()
    {
        using var fixture = await Fixture.CreateAsync();

        var first = await fixture.Service.CreateAsync(fixture.NewForm(
            fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(10, 0).ToTimeSpan(), TechnicianId));
        Assert.True(first.Succeeded, first.Message);

        var firstId = (await fixture.Db.Appointments.SingleAsync()).Id;
        var cancelled = await fixture.Service.ChangeStatusAsync(firstId, AppointmentStatus.Cancelled);
        Assert.True(cancelled.Succeeded, cancelled.Message);

        var second = await fixture.Service.CreateAsync(fixture.NewForm(
            fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(10, 0).ToTimeSpan(), TechnicianId));

        Assert.True(second.Succeeded, second.Message);
    }

    [Fact]
    public async Task Create_rejects_a_date_in_the_past()
    {
        using var fixture = await Fixture.CreateAsync();

        var form = fixture.NewForm(
            fixture.Customer.Id,
            fixture.Cleaning.Id,
            new TimeOnly(10, 0).ToTimeSpan(),
            TechnicianId);
        form.AppointmentDate = DateOnly.FromDateTime(DateTime.Now).AddDays(-1);

        var result = await fixture.Service.CreateAsync(form);

        Assert.False(result.Succeeded);
        Assert.Contains("today onwards", result.Message);
    }

    [Fact]
    public async Task Create_rejects_a_paused_service()
    {
        using var fixture = await Fixture.CreateAsync();

        await fixture.Catalogue.SetActiveAsync(fixture.Cleaning.Id, false);

        var result = await fixture.Service.CreateAsync(fixture.NewForm(
            fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(10, 0).ToTimeSpan()));

        Assert.False(result.Succeeded);
        Assert.Contains("paused", result.Message);
    }

    [Fact]
    public async Task Update_rejects_a_clash_but_allows_keeping_its_own_slot()
    {
        using var fixture = await Fixture.CreateAsync();

        var first = await fixture.Service.CreateAsync(fixture.NewForm(
            fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(10, 0).ToTimeSpan(), TechnicianId));
        Assert.True(first.Succeeded, first.Message);

        var second = await fixture.Service.CreateAsync(fixture.NewForm(
            fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(14, 0).ToTimeSpan(), TechnicianId));
        Assert.True(second.Succeeded, second.Message);

        var allAppointments = await fixture.Db.Appointments.ToListAsync();
        var secondId = allAppointments.Single(appointment => appointment.StartTime!.Value.Hours == 14).Id;

        var edit = new AppointmentFormViewModel
        {
            Id = secondId,
            CustomerId = fixture.Customer.Id,
            ServiceId = fixture.Cleaning.Id,
            TechnicianId = TechnicianId,
            AppointmentDate = Tomorrow,
            StartTime = new TimeOnly(10, 30).ToTimeSpan(),
            EstimatedCost = 2500m
        };

        var clash = await fixture.Service.UpdateAsync(edit);
        Assert.False(clash.Succeeded);
        Assert.Contains("overlaps", clash.Message);

        // Saving the appointment at its own time must not clash with itself.
        edit.StartTime = new TimeOnly(14, 0).ToTimeSpan();
        var unchanged = await fixture.Service.UpdateAsync(edit);
        Assert.True(unchanged.Succeeded, unchanged.Message);
    }

    [Fact]
    public async Task Confirm_requires_a_technician()
    {
        using var fixture = await Fixture.CreateAsync();

        var created = await fixture.Service.CreateAsync(fixture.NewForm(
            fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(10, 0).ToTimeSpan()));
        Assert.True(created.Succeeded, created.Message);

        var appointment = await fixture.Db.Appointments.SingleAsync();
        var result = await fixture.Service.ChangeStatusAsync(appointment.Id, AppointmentStatus.Confirmed);

        Assert.False(result.Succeeded);
        Assert.Contains("Assign a technician", result.Message);
        Assert.Equal(AppointmentStatus.Pending, (await fixture.Db.Appointments.SingleAsync()).Status);
    }

    [Fact]
    public async Task Status_changes_follow_the_booking_lifecycle()
    {
        using var fixture = await Fixture.CreateAsync();

        var created = await fixture.Service.CreateAsync(fixture.NewForm(
            fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(10, 0).ToTimeSpan(), TechnicianId));
        Assert.True(created.Succeeded, created.Message);
        var id = (await fixture.Db.Appointments.SingleAsync()).Id;

        Assert.True((await fixture.Service.ChangeStatusAsync(id, AppointmentStatus.Confirmed)).Succeeded);
        Assert.True((await fixture.Service.ChangeStatusAsync(id, AppointmentStatus.InProgress)).Succeeded);
        Assert.True((await fixture.Service.ChangeStatusAsync(id, AppointmentStatus.Completed)).Succeeded);

        Assert.Equal(AppointmentStatus.Completed, (await fixture.Db.Appointments.SingleAsync()).Status);
        Assert.NotNull((await fixture.Db.Appointments.SingleAsync()).UpdatedAt);
    }

    [Fact]
    public async Task Status_cannot_jump_from_pending_to_completed()
    {
        using var fixture = await Fixture.CreateAsync();

        await fixture.Service.CreateAsync(fixture.NewForm(
            fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(10, 0).ToTimeSpan(), TechnicianId));
        var id = (await fixture.Db.Appointments.SingleAsync()).Id;

        var result = await fixture.Service.ChangeStatusAsync(id, AppointmentStatus.Completed);

        Assert.False(result.Succeeded);
        Assert.Contains("cannot be marked as completed", result.Message);
    }

    [Fact]
    public async Task A_completed_appointment_cannot_be_edited()
    {
        using var fixture = await Fixture.CreateAsync();

        await fixture.Service.CreateAsync(fixture.NewForm(
            fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(10, 0).ToTimeSpan(), TechnicianId));
        var id = (await fixture.Db.Appointments.SingleAsync()).Id;
        await fixture.Service.ChangeStatusAsync(id, AppointmentStatus.Confirmed);
        await fixture.Service.ChangeStatusAsync(id, AppointmentStatus.Completed);

        var edit = fixture.NewForm(fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(15, 0).ToTimeSpan());
        edit.Id = id;

        var result = await fixture.Service.UpdateAsync(edit);

        Assert.False(result.Succeeded);
        Assert.Contains("completed", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Search_filters_by_period_status_and_customer()
    {
        using var fixture = await Fixture.CreateAsync();

        await fixture.Service.CreateAsync(fixture.NewForm(
            fixture.Customer.Id, fixture.Cleaning.Id, new TimeOnly(10, 0).ToTimeSpan(), TechnicianId));

        // A past appointment is inserted directly: the booking form refuses to create one.
        fixture.Db.Appointments.Add(new Appointment
        {
            ReferenceNumber = "AN-PAST-0001",
            CustomerId = fixture.Customer.Id,
            ServiceId = fixture.Cleaning.Id,
            AppointmentDate = DateOnly.FromDateTime(DateTime.Now).AddDays(-5),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(10, 30, 0),
            Status = AppointmentStatus.Completed,
            CreatedAt = DateTime.UtcNow.AddDays(-6)
        });
        await fixture.Db.SaveChangesAsync();

        var upcoming = await fixture.Service.SearchAsync(new AppointmentFilter { Scope = "upcoming" });
        var past = await fixture.Service.SearchAsync(new AppointmentFilter { Scope = "past" });
        var completed = await fixture.Service.SearchAsync(new AppointmentFilter
        {
            Scope = "all",
            Status = AppointmentStatus.Completed
        });
        var byName = await fixture.Service.SearchAsync(new AppointmentFilter
        {
            Scope = "all",
            Query = "Test Customer"
        });
        var byPhoneVariant = await fixture.Service.SearchAsync(new AppointmentFilter
        {
            Scope = "all",
            Query = "+977 98-0000-0001"
        });

        Assert.Equal(1, upcoming.TotalCount);
        Assert.Equal(1, past.TotalCount);
        Assert.Equal(1, completed.TotalCount);
        Assert.Equal("AN-PAST-0001", completed.Appointments[0].ReferenceNumber);
        Assert.Equal(2, byName.TotalCount);
        Assert.Equal(2, byPhoneVariant.TotalCount);
    }

    [Fact]
    public async Task Public_booking_creates_a_customer_and_a_pending_request()
    {
        using var fixture = await Fixture.CreateAsync();

        var result = await fixture.Service.CreatePublicBookingAsync(new PublicBookingFormViewModel
        {
            FullName = "  Nisha Karki ",
            PhoneNumber = "9855000111",
            Email = "nisha@example.com",
            City = "Bhaktapur",
            ServiceId = fixture.Cleaning.Id,
            Requirements = "Cloudy water."
        });

        Assert.True(result.Succeeded);
        var confirmation = result.Confirmation!;
        Assert.StartsWith("AN-", confirmation.ReferenceNumber);
        Assert.Equal("Nisha Karki", confirmation.CustomerName);
        Assert.Equal("Cloudy water.", (await fixture.Db.Appointments.SingleAsync()).Requirements);

        var customer = await fixture.Db.Customers.SingleAsync(entry => entry.PhoneNumber == "9855000111");
        Assert.Equal("9779855000111", customer.PhoneNormalized);
        Assert.Equal(AppointmentStatus.Pending, (await fixture.Db.Appointments.SingleAsync()).Status);
        Assert.Null((await fixture.Db.Appointments.SingleAsync()).AppointmentDate);
        Assert.Null((await fixture.Db.Appointments.SingleAsync()).StartTime);
    }

    [Fact]
    public async Task Public_booking_reuses_the_customer_with_the_same_number_in_another_format()
    {
        using var fixture = await Fixture.CreateAsync();

        await fixture.Service.CreatePublicBookingAsync(new PublicBookingFormViewModel
        {
            FullName = "Nisha Karki",
            PhoneNumber = "9855000111",
            City = "Bhaktapur",
            ServiceId = fixture.Cleaning.Id
        });

        var second = await fixture.Service.CreatePublicBookingAsync(new PublicBookingFormViewModel
        {
            FullName = "Nisha K.",
            PhoneNumber = "+977 98-5500-0111",
            City = "Bhaktapur",
            ServiceId = fixture.Cleaning.Id
        });

        Assert.True(second.Succeeded);
        Assert.Equal(1, await fixture.Db.Customers.CountAsync(customer => customer.PhoneNormalized == "9779855000111"));
        Assert.Equal(2, await fixture.Db.Appointments.CountAsync());
    }

    [Fact]
    public async Task Public_booking_rejects_a_paused_service()
    {
        using var fixture = await Fixture.CreateAsync();
        await fixture.Catalogue.SetActiveAsync(fixture.Cleaning.Id, false);

        var result = await fixture.Service.CreatePublicBookingAsync(new PublicBookingFormViewModel
        {
            FullName = "Nisha Karki",
            PhoneNumber = "9855000333",
            City = "Kathmandu",
            ServiceId = fixture.Cleaning.Id
        });

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.Contains("currently offer"));
        Assert.Equal(0, await fixture.Db.Appointments.CountAsync());
    }

    [Fact]
    public async Task Public_form_preselects_the_service_whose_slug_is_in_the_link()
    {
        using var fixture = await Fixture.CreateAsync();

        var form = await fixture.Service.NewPublicFormAsync("  AQUARIUM-CLEANING ");

        Assert.Equal(fixture.Cleaning.Id, form.ServiceId);
    }

    [Fact]
    public async Task Public_form_ignores_a_slug_it_does_not_offer()
    {
        using var fixture = await Fixture.CreateAsync();

        var form = await fixture.Service.NewPublicFormAsync("rocket-science");

        Assert.Null(form.ServiceId);
        Assert.NotEmpty(form.Services);
    }

    [Fact]
    public async Task Active_slugs_exclude_services_paused_in_the_catalogue()
    {
        using var fixture = await Fixture.CreateAsync();

        fixture.Db.Services.Add(new Service
        {
            Name = "Fish Health Consultation",
            Slug = "fish-health-consultation",
            Description = "Diagnosis and treatment plans.",
            BasePrice = 2000m,
            DurationMinutes = 45,
            Icon = "bi-heart-pulse",
            IsActive = false,
            CreatedAt = DateTime.UtcNow
        });
        await fixture.Db.SaveChangesAsync();

        var slugs = await fixture.Service.GetActiveServiceSlugsAsync();

        Assert.Contains("aquarium-cleaning", slugs);
        Assert.DoesNotContain("fish-health-consultation", slugs);
    }

    private sealed class Fixture : IDisposable
    {
        private Fixture(ApplicationDbContext db)
        {
            Db = db;
            Service = new AppointmentService(db);
            Catalogue = new ServiceCatalogueService(db);
        }

        public ApplicationDbContext Db { get; }
        public AppointmentService Service { get; }
        public ServiceCatalogueService Catalogue { get; }
        public Customer Customer { get; private init; } = null!;
        public Service Cleaning { get; private init; } = null!;

        public AppointmentFormViewModel NewForm(
            int customerId,
            int serviceId,
            TimeSpan start,
            string? technicianId = null) => new()
        {
            CustomerId = customerId,
            ServiceId = serviceId,
            TechnicianId = technicianId,
            AppointmentDate = Tomorrow,
            StartTime = start,
            AquariumType = "4 ft planted",
            Requirements = "Cloudy water",
            EstimatedCost = 2500m
        };

        public static async Task<Fixture> CreateAsync()
        {
            var connection = new SqliteConnection("Filename=:memory:");
            connection.Open();

            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(connection)
                .Options;

            var db = new ApplicationDbContext(options);
            await db.Database.EnsureCreatedAsync();

            var customer = new Customer
            {
                FullName = "Test Customer",
                PhoneNumber = "9800000001",
                PhoneNormalized = "9779800000001",
                City = "Kathmandu",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            var cleaning = new Service
            {
                Name = "Aquarium Cleaning",
                Slug = "aquarium-cleaning",
                Description = "Glass, substrate and filter cleaning with a water change.",
                BasePrice = 2500m,
                DurationMinutes = 90,
                Icon = "bi-stars",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            db.Customers.Add(customer);
            db.Services.Add(cleaning);

            var technicianRole = new IdentityRole
            {
                Id = "role-tech",
                Name = AppRoles.Technician,
                NormalizedName = AppRoles.Technician.ToUpperInvariant()
            };

            db.Roles.Add(technicianRole);

            foreach (var (id, name) in new[]
                     {
                         (TechnicianId, "Tek Nath"),
                         (OtherTechnicianId, "Suman Rai")
                     })
            {
                db.Users.Add(new ApplicationUser
                {
                    Id = id,
                    UserName = $"{id}@aquanepal.test",
                    NormalizedUserName = $"{id}@AQUANEPAL.TEST".ToUpperInvariant(),
                    Email = $"{id}@aquanepal.test",
                    FullName = name,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                });

                db.UserRoles.Add(new IdentityUserRole<string>
                {
                    UserId = id,
                    RoleId = technicianRole.Id
                });
            }

            await db.SaveChangesAsync();

            return new Fixture(db)
            {
                Customer = customer,
                Cleaning = cleaning
            };
        }

        public void Dispose() => Db.Dispose();
    }
}

