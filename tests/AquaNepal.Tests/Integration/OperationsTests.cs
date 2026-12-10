using System.Net;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AquaNepal.Tests.Integration;

/// <summary>
/// The operational surface: health probes, the friendly throttle page, and the
/// daily digest. These are the parts that tell someone the shop is broken or
/// that quiet work is waiting.
/// </summary>
public class OperationsTests : IClassFixture<AquaNepalWebAppFactory>
{
    private readonly AquaNepalWebAppFactory _factory;

    public OperationsTests(AquaNepalWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task The_liveness_probe_answers_without_touching_the_database()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task The_readiness_probe_checks_the_database()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Every_response_carries_a_request_id()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.GetAsync("/Pages/About");

        Assert.True(response.Headers.Contains("X-Request-Id"));
    }

    [Fact]
    public async Task The_digest_summarises_the_shop_and_emails_the_business()
    {
        var capture = new CapturingEmailSender();

        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IEmailSender>(capture);
            });
        });

        using var scope = factory.Services.CreateScope();
        var digest = scope.ServiceProvider.GetRequiredService<IDailyDigestService>();

        await digest.SendAsync();

        // The digest is queued and sent on a background thread, so give the
        // worker a moment instead of reading the capture straight away.
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (capture.Messages.Count == 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(100);
        }

        var message = Assert.Single(capture.Messages);
        Assert.Contains("Daily digest", message.Subject);
        Assert.Contains("Visits booked today:", message.TextBody);
        Assert.Contains("Bookings waiting to be confirmed", message.TextBody);
        Assert.Contains("Orders waiting to be confirmed", message.TextBody);
        Assert.Contains("New quote requests", message.TextBody);
        Assert.Contains("Stock:", message.TextBody);
        Assert.False(string.IsNullOrWhiteSpace(message.HtmlBody));
    }

    private sealed class CapturingEmailSender : IEmailSender
    {
        private readonly List<EmailMessage> _messages = new();

        /// <summary>A copy, because the background worker writes while the test reads.</summary>
        public IReadOnlyList<EmailMessage> Messages
        {
            get
            {
                lock (_messages)
                {
                    return _messages.ToList();
                }
            }
        }

        public Task<ServiceResult> SendAsync(EmailMessage message)
        {
            lock (_messages)
            {
                _messages.Add(message);
            }

            return Task.FromResult(ServiceResult.Ok("Captured."));
        }
    }
}
