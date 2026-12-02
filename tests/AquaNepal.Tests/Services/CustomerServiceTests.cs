using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Customers;
using AquaNepal.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Tests.Services;

/// <summary>
/// Exercises the customer business rules against a throwaway SQLite database,
/// so no SQL Server instance is needed to run the test suite.
/// </summary>
public class CustomerServiceTests
{
    private static ApplicationDbContext CreateDb()
    {
        var connection = new SqliteConnection("Filename=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;

        var db = new ApplicationDbContext(options);
        db.Database.EnsureCreated();
        return db;
    }

    private static CustomerFormViewModel NewCustomer(
        string name = "Ramesh Shrestha",
        string phone = "9800000001",
        string city = "Kathmandu") => new()
        {
            FullName = name,
            PhoneNumber = phone,
            Email = $"{name.Replace(" ", string.Empty).ToLowerInvariant()}@example.com",
            Address = "Baneshwor",
            City = city,
            Notes = "Corner tank, 4 feet.",
            IsActive = true
        };

    [Fact]
    public async Task Create_stores_trimmed_values()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        var result = await service.CreateAsync(new CustomerFormViewModel
        {
            FullName = "  Sita Sharma  ",
            PhoneNumber = " 9812345678 ",
            Email = "  sita@example.com ",
            Address = "  ",
            City = " Lalitpur ",
            Notes = "  Prefers morning visits.  "
        });

        Assert.True(result.Succeeded);

        var customer = await db.Customers.SingleAsync();
        Assert.Equal("Sita Sharma", customer.FullName);
        Assert.Equal("9812345678", customer.PhoneNumber);
        Assert.Equal("9779812345678", customer.PhoneNormalized);
        Assert.Equal("sita@example.com", customer.Email);
        Assert.Null(customer.Address);
        Assert.Equal("Lalitpur", customer.City);
        Assert.Equal("Prefers morning visits.", customer.Notes);
        Assert.True(customer.IsActive);
        Assert.Null(customer.UpdatedAt);
    }

    [Theory]
    [InlineData("+977 98-0000-0001")]
    [InlineData("980000000 1")]
    [InlineData("9779800000001")]
    [InlineData("009779800000001")]
    [InlineData("98000-000-01")]
    public async Task Create_rejects_the_same_number_typed_in_another_format(string variant)
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        await service.CreateAsync(NewCustomer("First Owner", "9800000001"));
        var duplicate = await service.CreateAsync(NewCustomer("Second Owner", variant));

        Assert.False(duplicate.Succeeded);
        Assert.Contains("already exists", duplicate.Message);
        Assert.Equal(1, await db.Customers.CountAsync());
        Assert.Equal("9800000001", (await db.Customers.SingleAsync()).PhoneNumber);
    }

    [Fact]
    public async Task Create_stores_one_readable_standard_number()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        var result = await service.CreateAsync(NewCustomer(phone: "+977 98-0000-0001"));

        Assert.True(result.Succeeded);

        var customer = await db.Customers.SingleAsync();
        Assert.Equal("9800000001", customer.PhoneNumber);
        Assert.Equal("9779800000001", customer.PhoneNormalized);
    }

    [Theory]
    [InlineData("12")]
    [InlineData("+977 98")]
    [InlineData("9800000001123456789")]
    public async Task Create_rejects_a_number_that_is_not_a_nepali_phone_number(string phone)
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        var result = await service.CreateAsync(NewCustomer(phone: phone));

        Assert.False(result.Succeeded);
        Assert.Contains("valid Nepali phone number", result.Message);
        Assert.Equal(0, await db.Customers.CountAsync());
    }

    [Fact]
    public async Task Create_rejects_a_phone_number_that_is_already_registered()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        await service.CreateAsync(NewCustomer(phone: "9801112233"));
        var duplicate = await service.CreateAsync(NewCustomer(name: "Another Person", phone: "9801112233"));

        Assert.False(duplicate.Succeeded);
        Assert.Contains("phone number", duplicate.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, await db.Customers.CountAsync());
    }

    [Fact]
    public async Task Search_matches_name_phone_email_and_city()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        await service.CreateAsync(NewCustomer("Ramesh Shrestha", "9800000001", "Kathmandu"));
        await service.CreateAsync(NewCustomer("Sita Sharma", "9800000002", "Lalitpur"));
        await service.CreateAsync(NewCustomer("Bikash Gurung", "9800000003", "Pokhara"));

        var byName = await service.SearchAsync("sharma", 1);
        Assert.Single(byName.Customers);
        Assert.Equal("Sita Sharma", byName.Customers[0].FullName);

        var byPhone = await service.SearchAsync("0000003", 1);
        Assert.Single(byPhone.Customers);
        Assert.Equal("Bikash Gurung", byPhone.Customers[0].FullName);

        var byCity = await service.SearchAsync("Lalitpur", 1);
        Assert.Single(byCity.Customers);

        var byEmail = await service.SearchAsync("bikashgurung@example.com", 1);
        Assert.Single(byEmail.Customers);
    }

    [Fact]
    public async Task Search_without_a_term_returns_everyone_alphabetically()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        await service.CreateAsync(NewCustomer("Sita Sharma", "9800000002"));
        await service.CreateAsync(NewCustomer("Bikash Gurung", "9800000003"));
        await service.CreateAsync(NewCustomer("Ramesh Shrestha", "9800000001"));

        var page = await service.SearchAsync(null, 1);

        Assert.Equal(3, page.TotalCount);
        Assert.Equal(
            new[] { "Bikash Gurung", "Ramesh Shrestha", "Sita Sharma" },
            page.Customers.Select(customer => customer.FullName).ToArray());
    }

    [Fact]
    public async Task Search_paginates_using_the_requested_page_size()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        for (var index = 1; index <= 25; index++)
        {
            await service.CreateAsync(NewCustomer($"Customer {index:00}", "98" + index.ToString("D8")));
        }

        var first = await service.SearchAsync(null, 1, pageSize: 10);
        var third = await service.SearchAsync(null, 3, pageSize: 10);

        Assert.Equal(25, first.TotalCount);
        Assert.Equal(3, first.TotalPages);
        Assert.Equal(10, first.Customers.Count);
        Assert.Equal(5, third.Customers.Count);
        Assert.True(third.HasPrevious);
        Assert.False(third.HasNext);
    }

    [Fact]
    public async Task Search_past_the_last_page_returns_an_empty_page()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);
        await service.CreateAsync(NewCustomer());

        var page = await service.SearchAsync(null, 99);

        Assert.Empty(page.Customers);
        Assert.Equal(1, page.TotalCount);
        Assert.Equal(99, page.Page);
    }

    [Fact]
    public async Task Search_treats_a_page_below_one_as_the_first_page()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);
        await service.CreateAsync(NewCustomer());

        var page = await service.SearchAsync(null, 0);

        Assert.Equal(1, page.Page);
        Assert.Single(page.Customers);
    }

    [Fact]
    public async Task GetProfile_returns_the_customer_details()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        await service.CreateAsync(NewCustomer("Sita Sharma", "9812345678", "Lalitpur"));
        var stored = await db.Customers.SingleAsync();

        var profile = await service.GetProfileAsync(stored.Id);

        Assert.NotNull(profile);
        Assert.Equal("Sita Sharma", profile!.FullName);
        Assert.Equal("9812345678", profile.PhoneNumber);
        Assert.Equal("Lalitpur", profile.City);
        Assert.Equal("Baneshwor", profile.Address);
        Assert.Equal("Corner tank, 4 feet.", profile.Notes);
        Assert.True(profile.IsActive);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(500)]
    public async Task GetProfile_returns_null_for_an_unknown_customer(int id)
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        Assert.Null(await service.GetProfileAsync(id));
    }

    [Fact]
    public async Task GetForEdit_returns_null_for_an_unknown_customer()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        Assert.Null(await service.GetForEditAsync(42));
    }

    [Fact]
    public async Task Update_saves_the_changed_details()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        await service.CreateAsync(NewCustomer());
        var stored = await db.Customers.SingleAsync();

        var result = await service.UpdateAsync(new CustomerFormViewModel
        {
            Id = stored.Id,
            FullName = "Ramesh Shrestha",
            PhoneNumber = "9855555555",
            Email = "ramesh.new@example.com",
            Address = "Jhamsikhel",
            City = "Lalitpur",
            Notes = "Added a second tank.",
            IsActive = false
        });

        Assert.True(result.Succeeded);

        var updated = await db.Customers.SingleAsync();
        Assert.Equal("9855555555", updated.PhoneNumber);
        Assert.Equal("ramesh.new@example.com", updated.Email);
        Assert.Equal("Jhamsikhel", updated.Address);
        Assert.Equal("Lalitpur", updated.City);
        Assert.Equal("Added a second tank.", updated.Notes);
        Assert.False(updated.IsActive);
        Assert.NotNull(updated.UpdatedAt);
    }

    [Fact]
    public async Task Update_keeps_the_customers_own_phone_number()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        await service.CreateAsync(NewCustomer(phone: "9800000001"));
        var stored = await db.Customers.SingleAsync();

        var result = await service.UpdateAsync(new CustomerFormViewModel
        {
            Id = stored.Id,
            FullName = "Ramesh Shrestha",
            PhoneNumber = "9800000001",
            City = "Kathmandu"
        });

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task Update_rejects_a_phone_number_used_by_another_customer()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        await service.CreateAsync(NewCustomer("Ramesh Shrestha", "9800000001"));
        await service.CreateAsync(NewCustomer("Sita Sharma", "9800000002"));
        var second = await db.Customers.SingleAsync(customer => customer.PhoneNumber == "9800000002");

        var result = await service.UpdateAsync(new CustomerFormViewModel
        {
            Id = second.Id,
            FullName = "Sita Sharma",
            PhoneNumber = "9800000001",
            City = "Kathmandu"
        });

        Assert.False(result.Succeeded);
        Assert.Contains("Another customer", result.Message);
        Assert.Equal("9800000002", (await db.Customers.SingleAsync(customer => customer.Id == second.Id)).PhoneNumber);
    }

    [Fact]
    public async Task Update_rejects_another_customers_number_in_a_different_format()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        await service.CreateAsync(NewCustomer("Ramesh Shrestha", "9800000001"));
        await service.CreateAsync(NewCustomer("Sita Sharma", "9800000002"));
        var second = await db.Customers.SingleAsync(customer => customer.PhoneNumber == "9800000002");

        var result = await service.UpdateAsync(new CustomerFormViewModel
        {
            Id = second.Id,
            FullName = "Sita Sharma",
            PhoneNumber = "+977 98-0000-000 1",
            City = "Kathmandu"
        });

        Assert.False(result.Succeeded);
        Assert.Contains("Another customer", result.Message);
        Assert.Equal("9800000002", (await db.Customers.SingleAsync(customer => customer.Id == second.Id)).PhoneNumber);
    }

    [Fact]
    public async Task Update_stores_the_number_in_the_standard_format()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        await service.CreateAsync(NewCustomer());
        var stored = await db.Customers.SingleAsync();

        var result = await service.UpdateAsync(new CustomerFormViewModel
        {
            Id = stored.Id,
            FullName = "Ramesh Shrestha",
            PhoneNumber = "00977 985-555-5555",
            City = "Kathmandu"
        });

        Assert.True(result.Succeeded);

        var updated = await db.Customers.SingleAsync();
        Assert.Equal("9855555555", updated.PhoneNumber);
        Assert.Equal("9779855555555", updated.PhoneNormalized);
    }

    [Fact]
    public async Task Search_finds_a_customer_when_the_number_is_typed_in_another_format()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        await service.CreateAsync(NewCustomer("Ramesh Shrestha", "9800000001"));

        var page = await service.SearchAsync("+977 98-0000-0001", 1);

        Assert.Single(page.Customers);
        Assert.Equal("Ramesh Shrestha", page.Customers[0].FullName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(999)]
    public async Task Update_fails_when_the_customer_does_not_exist(int? id)
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        var result = await service.UpdateAsync(new CustomerFormViewModel
        {
            Id = id,
            FullName = "Nobody",
            PhoneNumber = "9800000009",
            City = "Kathmandu"
        });

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task SetActive_marks_a_customer_inactive_and_back_again()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        await service.CreateAsync(NewCustomer());
        var stored = await db.Customers.SingleAsync();

        var deactivate = await service.SetActiveAsync(stored.Id, false);
        Assert.True(deactivate.Succeeded);
        Assert.False((await db.Customers.SingleAsync()).IsActive);

        var reactivate = await service.SetActiveAsync(stored.Id, true);
        Assert.True(reactivate.Succeeded);
        Assert.True((await db.Customers.SingleAsync()).IsActive);
    }

    [Fact]
    public async Task SetActive_fails_for_an_unknown_customer()
    {
        using var db = CreateDb();
        var service = new CustomerService(db);

        var result = await service.SetActiveAsync(404, false);

        Assert.False(result.Succeeded);
    }
}
