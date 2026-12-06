using System.Net;
using AquaNepal.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AquaNepal.Tests.Integration;

/// <summary>
/// Drives the maintenance plan admin screens through the real pipeline: a plan
/// is created, edited (including its free-text billing rhythm) and deleted, and
/// the public Services page reflects each step.
/// </summary>
public class MaintenancePlanAdminTests : IClassFixture<AquaNepalWebAppFactory>
{
    private readonly AquaNepalWebAppFactory _factory;

    public MaintenancePlanAdminTests(AquaNepalWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task A_plan_can_be_created_edited_and_deleted_from_the_admin_area()
    {
        using var client = _factory.CreateTestClient();
        await client.SignInAsync(AquaNepalWebAppFactory.AdminEmail, AquaNepalWebAppFactory.AdminPassword);

        var title = "Test plan " + Guid.NewGuid().ToString("N")[..8];
        var planId = 0;

        try
        {
            var token = await client.GetAntiforgeryTokenAsync("/Admin/MaintenancePlans/Create");
            using var createForm = PlanForm(
                token: token,
                frequency: "Twice weekly",
                title: title,
                description: "A plan created by the integration test.",
                priceText: "From NPR 1,234 / month",
                sortOrder: 42);

            var createResponse = await client.PostAsync("/Admin/MaintenancePlans/Create", createForm);
            Assert.Equal(HttpStatusCode.Redirect, createResponse.StatusCode);

            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var plan = await db.MaintenancePlans.AsNoTracking().SingleAsync(entry => entry.Title == title);
                planId = plan.Id;

                Assert.Equal("Twice weekly", plan.Frequency);
                Assert.Equal("From NPR 1,234 / month", plan.PriceText);
                Assert.Equal(42, plan.SortOrder);
            }

            var publicPage = await client.GetAsync("/Pages/Services");
            Assert.Equal(HttpStatusCode.OK, publicPage.StatusCode);
            var publicHtml = await publicPage.Content.ReadAsStringAsync();
            Assert.Contains(title, publicHtml);
            Assert.Contains("From NPR 1,234 / month", publicHtml);

            // Edit every visible element, including changing the billing rhythm.
            var editToken = await client.GetAntiforgeryTokenAsync($"/Admin/MaintenancePlans/Edit/{planId}");
            using var editForm = PlanForm(
                token: editToken,
                frequency: "Every visit",
                title: title + " updated",
                description: "The plan after editing.",
                priceText: "From NPR 1,234 / every visit",
                sortOrder: 7,
                planId: planId);

            var editResponse = await client.PostAsync("/Admin/MaintenancePlans/Edit", editForm);
            Assert.Equal(HttpStatusCode.Redirect, editResponse.StatusCode);

            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var plan = await db.MaintenancePlans.AsNoTracking().SingleAsync(entry => entry.Id == planId);

                Assert.Equal("Every visit", plan.Frequency);
                Assert.Equal("From NPR 1,234 / every visit", plan.PriceText);
                Assert.Equal("The plan after editing.", plan.Description);
                Assert.Equal(7, plan.SortOrder);
            }

            publicPage = await client.GetAsync("/Pages/Services");
            publicHtml = await publicPage.Content.ReadAsStringAsync();
            Assert.Contains("From NPR 1,234 / every visit", publicHtml);
            Assert.Contains(title + " updated", publicHtml);

            // Delete it; both the admin list and the public page drop the card.
            var deleteToken = await client.GetAntiforgeryTokenAsync("/Admin/MaintenancePlans");
            using var deleteForm = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["id"] = planId.ToString(),
                ["__RequestVerificationToken"] = deleteToken
            });

            var deleteResponse = await client.PostAsync("/Admin/MaintenancePlans/Delete", deleteForm);
            Assert.Equal(HttpStatusCode.Redirect, deleteResponse.StatusCode);

            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                Assert.False(await db.MaintenancePlans.AnyAsync(entry => entry.Id == planId));
            }

            publicHtml = await (await client.GetAsync("/Pages/Services")).Content.ReadAsStringAsync();
            Assert.DoesNotContain("From NPR 1,234 / every visit", publicHtml);
            planId = 0;
        }
        finally
        {
            if (planId != 0)
            {
                using var scope = _factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var plan = await db.MaintenancePlans.FirstOrDefaultAsync(entry => entry.Id == planId);

                if (plan is not null)
                {
                    db.MaintenancePlans.Remove(plan);
                    await db.SaveChangesAsync();
                }
            }
        }
    }

    [Fact]
    public async Task Blank_fields_are_rejected_and_nothing_is_saved()
    {
        using var client = _factory.CreateTestClient();
        await client.SignInAsync(AquaNepalWebAppFactory.AdminEmail, AquaNepalWebAppFactory.AdminPassword);

        int before;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            before = await db.MaintenancePlans.CountAsync();
        }

        var token = await client.GetAntiforgeryTokenAsync("/Admin/MaintenancePlans/Create");
        using var form = PlanForm(
            token: token,
            frequency: "",
            title: "",
            description: "",
            priceText: "",
            sortOrder: 1);

        var response = await client.PostAsync("/Admin/MaintenancePlans/Create", form);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.Equal(before, await db.MaintenancePlans.CountAsync());
        }
    }

    private static FormUrlEncodedContent PlanForm(
        string token,
        string frequency,
        string title,
        string description,
        string priceText,
        int sortOrder,
        int? planId = null)
    {
        var fields = new Dictionary<string, string>
        {
            ["Frequency"] = frequency,
            ["Title"] = title,
            ["Description"] = description,
            ["PriceText"] = priceText,
            ["SortOrder"] = sortOrder.ToString(),
            ["__RequestVerificationToken"] = token
        };

        if (planId is not null)
        {
            fields["Id"] = planId.Value.ToString();
        }

        return new FormUrlEncodedContent(fields);
    }
}
