using System.Net;
using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AquaNepal.Tests.Integration;

/// <summary>
/// The public write forms (order, checkout, booking, quote, feedback, review)
/// are the ones a script would use to fill the back office. Each must drop a
/// honeypot-filled submission silently, and they must share the per-IP rate
/// limit so a flood of posts is refused instead of queued.
/// </summary>
public class PublicFormProtectionTests : IClassFixture<AquaNepalWebAppFactory>
{
    /// <summary>Must match the "public-forms" policy in Program.cs.</summary>
    private const int SubmissionLimitPerMinute = 10;

    private const string ProductSlug = "led-planted-light-60cm";

    private readonly AquaNepalWebAppFactory _factory;

    public PublicFormProtectionTests(AquaNepalWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Every_public_write_form_carries_a_honeypot_field()
    {
        using var client = _factory.CreateTestClient();

        var productHtml = await (await client.GetAsync($"/products/{ProductSlug}")).Content.ReadAsStringAsync();
        Assert.Contains("name=\"Order.Website\"", productHtml);   // single-product order

        // The page also renders the stock-alert form with the same field name,
        // so scope the review check to the review form itself.
        var reviewForm = productHtml[productHtml.IndexOf("Leave a review", StringComparison.Ordinal)..];
        Assert.Contains("name=\"Website\"", reviewForm);

        var quoteHtml = await (await client.GetAsync("/custom-quote")).Content.ReadAsStringAsync();
        Assert.Contains("name=\"Website\"", quoteHtml);

        var bookingHtml = await (await client.GetAsync("/Pages/BookAppointment")).Content.ReadAsStringAsync();
        Assert.Contains("name=\"Website\"", bookingHtml);

        var feedbackHtml = await (await client.GetAsync("/Pages/Feedback")).Content.ReadAsStringAsync();
        Assert.Contains("name=\"Website\"", feedbackHtml);

        // The checkout honeypot only renders once the cart holds something.
        var addToken = await client.GetAntiforgeryTokenAsync($"/products/{ProductSlug}");
        var added = await client.PostAsync($"/cart/add/{ProductSlug}", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["quantity"] = "1",
                ["__RequestVerificationToken"] = addToken
            }));
        Assert.Equal(HttpStatusCode.Redirect, added.StatusCode);

        var checkoutHtml = await (await client.GetAsync("/checkout")).Content.ReadAsStringAsync();
        Assert.Contains("name=\"Order.Website\"", checkoutHtml);
    }

    [Fact]
    public async Task A_honeypot_filled_product_order_never_reaches_the_queue()
    {
        var phone = UniquePhone();

        using var client = _factory.CreateTestClient();
        var token = await client.GetAntiforgeryTokenAsync($"/products/{ProductSlug}");
        var guard = await client.GetFormGuardTokenAsync($"/products/{ProductSlug}");

        var response = await client.PostAsync($"/products/{ProductSlug}/order", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["Order.FullName"] = "Spam Bot",
                ["Order.PhoneNumber"] = phone,
                ["Order.City"] = "Kathmandu",
                ["Order.Quantity"] = "1",
                ["Order.Fulfilment"] = nameof(FulfilmentMethod.Pickup),
                ["Order.Website"] = "https://spam.example",
                ["__formGuard"] = guard,
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/products", response.Headers.Location!.ToString());
        Assert.Equal(0, await OrdersForPhoneAsync(phone));
    }

    [Fact]
    public async Task A_honeypot_filled_checkout_never_reaches_the_queue()
    {
        var phone = UniquePhone();

        using var client = _factory.CreateTestClient();
        var addToken = await client.GetAntiforgeryTokenAsync($"/products/{ProductSlug}");
        var added = await client.PostAsync($"/cart/add/{ProductSlug}", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["quantity"] = "1",
                ["__RequestVerificationToken"] = addToken
            }));
        Assert.Equal(HttpStatusCode.Redirect, added.StatusCode);

        var token = await client.GetAntiforgeryTokenAsync("/checkout");
        var guard = await client.GetFormGuardTokenAsync("/checkout");

        var response = await client.PostAsync("/checkout", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["Order.FullName"] = "Spam Bot",
                ["Order.PhoneNumber"] = phone,
                ["Order.City"] = "Kathmandu",
                ["Order.Fulfilment"] = nameof(FulfilmentMethod.Pickup),
                ["Order.Website"] = "https://spam.example",
                ["__formGuard"] = guard,
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/cart", response.Headers.Location!.ToString());
        Assert.Equal(0, await OrdersForPhoneAsync(phone));
    }

    [Fact]
    public async Task A_honeypot_filled_booking_request_is_dropped()
    {
        var phone = UniquePhone();
        var before = await CountAsync(db => db.Appointments.CountAsync());

        using var client = _factory.CreateTestClient();
        var token = await client.GetAntiforgeryTokenAsync("/Pages/BookAppointment");
        var guard = await client.GetFormGuardTokenAsync("/Pages/BookAppointment");

        var response = await client.PostAsync("/Pages/BookAppointment", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["FullName"] = "Spam Bot",
                ["PhoneNumber"] = phone,
                ["City"] = "Kathmandu",
                ["Website"] = "https://spam.example",
                ["__formGuard"] = guard,
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Pages/BookAppointment", response.Headers.Location!.ToString());
        Assert.Equal(before, await CountAsync(db => db.Appointments.CountAsync()));
    }

    [Fact]
    public async Task A_honeypot_filled_quote_request_is_dropped()
    {
        var phone = UniquePhone();
        var before = await CountAsync(db => db.QuoteRequests.CountAsync());

        using var client = _factory.CreateTestClient();
        var token = await client.GetAntiforgeryTokenAsync("/custom-quote");
        var guard = await client.GetFormGuardTokenAsync("/custom-quote");

        var response = await client.PostAsync("/custom-quote", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["FullName"] = "Spam Bot",
                ["PhoneNumber"] = phone,
                ["City"] = "Kathmandu",
                ["Details"] = "Cheap advertising placed through your contact form.",
                ["Website"] = "https://spam.example",
                ["__formGuard"] = guard,
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Pages/Contact", response.Headers.Location!.ToString());
        Assert.Equal(before, await CountAsync(db => db.QuoteRequests.CountAsync()));
    }

    [Fact]
    public async Task A_honeypot_filled_feedback_entry_is_dropped()
    {
        var before = await CountAsync(db => db.Feedback.CountAsync());

        using var client = _factory.CreateTestClient();
        var token = await client.GetAntiforgeryTokenAsync("/Pages/Feedback");
        var guard = await client.GetFormGuardTokenAsync("/Pages/Feedback");

        var response = await client.PostAsync("/Pages/Feedback", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["FullName"] = "Spam Bot",
                ["PhoneNumber"] = UniquePhone(),
                ["Rating"] = "5",
                ["Message"] = "Buy cheap followers at spam dot example.",
                ["Website"] = "https://spam.example",
                ["__formGuard"] = guard,
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(before, await CountAsync(db => db.Feedback.CountAsync()));
    }

    [Fact]
    public async Task A_honeypot_filled_review_is_dropped()
    {
        var before = await CountAsync(db => db.ProductReviews.CountAsync());

        using var client = _factory.CreateTestClient();
        var token = await client.GetAntiforgeryTokenAsync($"/products/{ProductSlug}");
        var guard = await client.GetFormGuardTokenAsync($"/products/{ProductSlug}");

        var response = await client.PostAsync($"/products/{ProductSlug}/reviews", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["Name"] = "Spam Bot",
                ["Rating"] = "5",
                ["Comment"] = "Visit spam dot example for cheap backlinks.",
                ["Website"] = "https://spam.example",
                ["__formGuard"] = guard,
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains($"/products/{ProductSlug}", response.Headers.Location!.ToString());
        Assert.Equal(before, await CountAsync(db => db.ProductReviews.CountAsync()));
    }

    [Fact]
    public async Task Public_form_submissions_are_refused_after_the_per_ip_limit()
    {
        // A dedicated host, so earlier tests in this class cannot consume the
        // permits this one is counting.
        using var factory = new AquaNepalWebAppFactory();
        using var client = factory.CreateTestClient();

        var token = await client.GetAntiforgeryTokenAsync("/Pages/Feedback");
        var guard = await client.GetFormGuardTokenAsync("/Pages/Feedback");

        // The honeypot keeps these posts out of the database; the rate limiter
        // still counts them, which is what this test is about.
        for (var attempt = 0; attempt < SubmissionLimitPerMinute; attempt++)
        {
            var response = await client.PostAsync("/Pages/Feedback", FeedbackForm(token, guard));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        }

        var refused = await client.PostAsync("/Pages/Feedback", FeedbackForm(token, guard));

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);

        // A bare 429 leaves the visitor with nothing to do; the page explains
        // the wait and Retry-After tells browsers and crawlers when to return.
        Assert.True(refused.Headers.RetryAfter is not null);
        Assert.Contains("too many requests", await refused.Content.ReadAsStringAsync(),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_public_form_post_without_a_timing_token_is_refused()
    {
        var before = await CountAsync(db => db.Feedback.CountAsync());

        using var client = _factory.CreateTestClient();
        var token = await client.GetAntiforgeryTokenAsync("/Pages/Feedback");

        // Deliberately no __formGuard: this is what a script that never loaded
        // the page sends.
        var response = await client.PostAsync("/Pages/Feedback", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["FullName"] = "Direct Poster",
                ["PhoneNumber"] = "9800000002",
                ["Rating"] = "5",
                ["Message"] = "This submission should never be stored by the test.",
                ["__RequestVerificationToken"] = token
            }));

        // With no Referer to go back to, the visitor is sent to the home page
        // rather than left on a dead end; the point is that nothing is stored.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location!.ToString());
        Assert.Equal(before, await CountAsync(db => db.Feedback.CountAsync()));
    }

    private static FormUrlEncodedContent FeedbackForm(string token, string guard) =>
        new(new Dictionary<string, string>
        {
            ["FullName"] = "Rate Limit Bot",
            ["PhoneNumber"] = "9800000000",
            ["Rating"] = "5",
            ["Message"] = "This submission should never be stored by the test.",
            ["Website"] = "https://spam.example",
            ["__formGuard"] = guard,
            ["__RequestVerificationToken"] = token
        });

    private async Task<int> CountAsync(Func<ApplicationDbContext, Task<int>> count)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await count(db);
    }

    private Task<int> OrdersForPhoneAsync(string phone) =>
        CountAsync(db => db.Orders.CountAsync(order => order.Customer!.PhoneNumber.Contains(phone)));

    private static string UniquePhone() =>
        "98" + Random.Shared.Next(10000000, 99999999).ToString("D8")[..8];
}
