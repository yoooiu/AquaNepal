using System.Net;

namespace AquaNepal.Tests.Integration;

public class AuthenticationTests : IClassFixture<AquaNepalWebAppFactory>
{
    private readonly AquaNepalWebAppFactory _factory;

    public AuthenticationTests(AquaNepalWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Admin_dashboard_redirects_anonymous_users_to_login()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.GetAsync("/Admin/Dashboard");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Staff_management_redirects_anonymous_users_to_login()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.GetAsync("/Admin/Staff");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Login_page_renders_the_sign_in_form()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.GetAsync("/Account/Login");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Sign in", html);
        Assert.Contains("__RequestVerificationToken", html);
        Assert.Contains("name=\"Password\"", html);
    }

    [Fact]
    public async Task Wrong_password_is_rejected_without_signing_in()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.SignInAsync(AquaNepalWebAppFactory.AdminEmail, "WrongPass123");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Invalid email or password.", html);

        var dashboard = await client.GetAsync("/Admin/Dashboard");
        Assert.Equal(HttpStatusCode.Redirect, dashboard.StatusCode);
    }

    [Fact]
    public async Task Valid_admin_credentials_reach_the_dashboard()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.SignInAsync(
            AquaNepalWebAppFactory.AdminEmail,
            AquaNepalWebAppFactory.AdminPassword);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Admin", response.Headers.Location!.ToString());

        var dashboard = await client.GetAsync("/Admin/Dashboard");
        var html = await dashboard.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
        Assert.Contains("Business at a glance", html);
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        using var client = _factory.CreateTestClient();
        await client.SignInAsync(AquaNepalWebAppFactory.AdminEmail, AquaNepalWebAppFactory.AdminPassword);

        var token = await client.GetAntiforgeryTokenAsync("/Admin/Dashboard");
        var logout = await client.PostAsync("/Account/Logout", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));

        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);

        var dashboard = await client.GetAsync("/Admin/Dashboard");
        Assert.Equal(HttpStatusCode.Redirect, dashboard.StatusCode);
        Assert.Contains("/Account/Login", dashboard.Headers.Location!.ToString());
    }
}
