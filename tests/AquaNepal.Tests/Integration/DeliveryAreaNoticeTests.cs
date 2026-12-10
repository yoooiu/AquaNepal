using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace AquaNepal.Tests.Integration;

/// <summary>
/// Orders:DeliveryCities is an opt-in delivery area. When it names a few cities
/// the cart and the checkout must say so, so a customer outside the area learns
/// about pickup before they fill in the order form. With the setting empty the
/// notice must stay away, because delivery is offered everywhere then.
/// </summary>
public class DeliveryAreaNoticeTests
{
    private const string ProductSlug = "led-planted-light-60cm";
    private const string TwoCitiesNotice = "We deliver to Kathmandu, Lalitpur only.";

    [Fact]
    public async Task The_cart_and_the_checkout_name_the_configured_delivery_cities()
    {
        using var factory = new DeliveryAreaFactory("Kathmandu, Lalitpur");
        using var client = factory.CreateTestClient();

        await FillCartAsync(client);

        var cart = await GetHtmlAsync(client, "/cart");
        Assert.Contains(TwoCitiesNotice, cart);

        var checkout = await GetHtmlAsync(client, "/checkout");
        Assert.Contains(TwoCitiesNotice, checkout);
    }

    [Fact]
    public async Task The_notice_is_absent_when_no_delivery_area_is_configured()
    {
        using var factory = new DeliveryAreaFactory(string.Empty);
        using var client = factory.CreateTestClient();

        await FillCartAsync(client);

        var cart = await GetHtmlAsync(client, "/cart");
        Assert.DoesNotContain("We deliver to", cart);

        var checkout = await GetHtmlAsync(client, "/checkout");
        Assert.DoesNotContain("We deliver to", checkout);
    }

    private static async Task FillCartAsync(HttpClient client)
    {
        var token = await client.GetAntiforgeryTokenAsync($"/products/{ProductSlug}");

        var added = await client.PostAsync($"/cart/add/{ProductSlug}", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["quantity"] = "1",
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, added.StatusCode);
    }

    private static async Task<string> GetHtmlAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>
    /// Same test host as the other integration tests, with the delivery area
    /// supplied as in-memory configuration so the process-wide environment is
    /// never changed for tests that run in parallel.
    /// </summary>
    private sealed class DeliveryAreaFactory : AquaNepalWebAppFactory
    {
        private readonly string _deliveryCities;

        public DeliveryAreaFactory(string deliveryCities)
        {
            _deliveryCities = deliveryCities;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);

            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [$"{AquaNepal.Web.Models.OrderSettings.SectionName}:DeliveryCities"] = _deliveryCities
                }));
        }
    }
}
