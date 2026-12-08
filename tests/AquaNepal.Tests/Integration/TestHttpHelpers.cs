using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AquaNepal.Tests.Integration;

internal static class TestHttpHelpers
{
    private static readonly Regex TokenPattern = new(
        "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"",
        RegexOptions.Compiled);

    private static readonly Regex GuardPattern = new(
        "name=\"__formGuard\"[^>]*value=\"([^\"]+)\"",
        RegexOptions.Compiled);

    public static HttpClient CreateTestClient(this AquaNepalWebAppFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

    public static async Task<string> GetAntiforgeryTokenAsync(this HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();

        var html = await response.Content.ReadAsStringAsync();
        var match = TokenPattern.Match(html);

        Assert.True(match.Success, $"No antiforgery token found on {url}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    /// <summary>
    /// Reads the timing-guard token a public form rendered. The test host sets
    /// AntiSpam:MinSubmitSeconds to 0, so a token is valid immediately; the age
    /// rule itself is covered by the guard's own unit test.
    /// </summary>
    public static async Task<string> GetFormGuardTokenAsync(this HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();

        var html = await response.Content.ReadAsStringAsync();
        var match = GuardPattern.Match(html);

        Assert.True(match.Success, $"No form guard token found on {url}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    public static async Task<HttpResponseMessage> SignInAsync(
        this HttpClient client,
        string email,
        string password)
    {
        var token = await client.GetAntiforgeryTokenAsync("/Account/Login");

        return await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = password,
            ["RememberMe"] = "false",
            ["__RequestVerificationToken"] = token
        }));
    }
}
