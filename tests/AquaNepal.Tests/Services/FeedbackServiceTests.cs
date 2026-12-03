using AquaNepal.Web.Data;
using AquaNepal.Web.Models.ViewModels.Feedback;
using AquaNepal.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Tests.Services;

/// <summary>
/// The review rules: a submission starts unpublished, only published reviews
/// reach the home page, and the newest three are used.
/// </summary>
public class FeedbackServiceTests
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

    private static FeedbackFormViewModel NewFeedback(
        string name = "Sujata Shrestha",
        int rating = 5) => new()
    {
        FullName = $"  {name}  ",
        PhoneNumber = " 9812345678 ",
        Email = "  sujata@example.com ",
        Rating = rating,
        Message = "  The planted tank installation was flawless and the follow-up visit was on time.  "
    };

    [Fact]
    public async Task Submit_stores_trimmed_values_and_leaves_the_review_unpublished()
    {
        using var db = CreateDb();
        var service = new FeedbackService(db);

        var result = await service.SubmitAsync(NewFeedback());

        Assert.True(result.Succeeded, result.Message);

        var stored = await db.Feedback.SingleAsync();
        Assert.Equal("Sujata Shrestha", stored.FullName);
        Assert.Equal("9812345678", stored.PhoneNumber);
        Assert.Equal("sujata@example.com", stored.Email);
        Assert.Equal(5, stored.Rating);
        Assert.StartsWith("The planted tank installation", stored.Message);
        Assert.False(stored.IsPublished);
        Assert.Null(stored.PublishedAt);
    }

    [Fact]
    public async Task Submit_rejects_a_rating_outside_one_to_five()
    {
        using var db = CreateDb();
        var service = new FeedbackService(db);

        var result = await service.SubmitAsync(NewFeedback(rating: 0));

        Assert.False(result.Succeeded);
        Assert.Equal(0, await db.Feedback.CountAsync());
    }

    [Fact]
    public async Task Only_published_reviews_reach_the_home_page_newest_first()
    {
        using var db = CreateDb();
        var service = new FeedbackService(db);

        for (var index = 1; index <= 4; index++)
        {
            await service.SubmitAsync(NewFeedback($"Customer {index}"));
        }

        var ids = await db.Feedback.OrderBy(entry => entry.Id).Select(entry => entry.Id).ToListAsync();

        // Publish the two oldest, plus one in the middle.
        await service.SetPublishedAsync(ids[0], true);
        await service.SetPublishedAsync(ids[1], true);
        await service.SetPublishedAsync(ids[2], true);

        var testimonials = await service.GetPublishedTestimonialsAsync(limit: 2);

        Assert.Equal(2, testimonials.Count);
        Assert.Equal("Customer 3", testimonials[0].CustomerName);
        Assert.Equal("Customer 2", testimonials[1].CustomerName);
        Assert.All(testimonials, testimonial => Assert.Equal(5, testimonial.Rating));
    }

    [Fact]
    public async Task Unpublishing_removes_a_review_from_the_home_page()
    {
        using var db = CreateDb();
        var service = new FeedbackService(db);

        await service.SubmitAsync(NewFeedback());
        var stored = await db.Feedback.SingleAsync();

        await service.SetPublishedAsync(stored.Id, true);
        Assert.Single(await service.GetPublishedTestimonialsAsync());

        await service.SetPublishedAsync(stored.Id, false);

        Assert.Empty(await service.GetPublishedTestimonialsAsync());
        Assert.Null((await db.Feedback.SingleAsync()).PublishedAt);
    }

    [Fact]
    public async Task Search_filters_by_status_and_counts_each_queue()
    {
        using var db = CreateDb();
        var service = new FeedbackService(db);

        await service.SubmitAsync(NewFeedback("Sujata Shrestha"));
        await service.SubmitAsync(NewFeedback("Bikash Tamang"));

        var published = await db.Feedback.SingleAsync(entry => entry.FullName == "Bikash Tamang");
        await service.SetPublishedAsync(published.Id, true);

        var pending = await service.SearchAsync(new FeedbackFilter { Published = false });

        Assert.Single(pending.Feedback);
        Assert.Equal("Sujata Shrestha", pending.Feedback[0].FullName);
        Assert.Equal(1, pending.PublishedCount);
        Assert.Equal(1, pending.PendingCount);

        var search = await service.SearchAsync(new FeedbackFilter { Query = "Bikash" });

        Assert.Single(search.Feedback);
        Assert.True(search.Feedback[0].IsPublished);
    }
}
