using System.Net;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using AquaNepal.Web.Models;
using Microsoft.Extensions.Options;

namespace AquaNepal.Web.Services;

/// <summary>One message. Every notification carries both a text and an HTML body.</summary>
public sealed record EmailMessage(string To, string Subject, string TextBody, string? HtmlBody = null)
{
    public static EmailMessage Text(string to, string subject, string body) =>
        new(to, subject, body);
}

/// <summary>
/// Sends an email. When the Email section is not configured this reports a
/// failure instead of throwing, so public forms still work and the admin can see
/// what is waiting to be sent. Three providers are supported: SMTP, and the
/// Resend and Brevo HTTP APIs for hosts that block outbound port 587.
/// </summary>
public interface IEmailSender
{
    Task<ServiceResult> SendAsync(EmailMessage message);
}

public class EmailSender : IEmailSender
{
    /// <summary>Registered with this name in Program.cs so the timeout is set once.</summary>
    public const string HttpClientName = "email";

    private readonly EmailSettings _settings;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<EmailSender> _logger;

    public EmailSender(
        IOptions<EmailSettings> settings,
        IHttpClientFactory httpClientFactory,
        ILogger<EmailSender> logger)
    {
        _settings = settings.Value;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<ServiceResult> SendAsync(EmailMessage message)
    {
        if (string.IsNullOrWhiteSpace(message.To))
        {
            return ServiceResult.Fail("No recipient address was given.");
        }

        if (!_settings.Enabled)
        {
            _logger.LogInformation(
                "Email is not configured; '{Subject}' for {Recipient} was not sent.",
                message.Subject, message.To);

            return ServiceResult.Fail(
                "Email is not configured yet. Add the Email section to appsettings to send messages.");
        }

        try
        {
            return ProviderName() switch
            {
                "resend" => await SendWithResendAsync(message),
                "brevo" => await SendWithBrevoAsync(message),
                _ => await SendWithSmtpAsync(message)
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not send '{Subject}' to {Recipient}.", message.Subject, message.To);
            return ServiceResult.Fail(
                "The email could not be sent. Check the Email settings and the provider account.");
        }
    }

    private string ProviderName() =>
        string.IsNullOrWhiteSpace(_settings.Provider) ? "smtp" : _settings.Provider.Trim().ToLowerInvariant();

    private async Task<ServiceResult> SendWithSmtpAsync(EmailMessage message)
    {
        if (string.IsNullOrWhiteSpace(_settings.Host) || string.IsNullOrWhiteSpace(_settings.FromAddress))
        {
            _logger.LogWarning("Email is enabled but Host or FromAddress is missing.");
            return ServiceResult.Fail("Email is enabled but the SMTP host or sender address is missing.");
        }

        using var mail = new MailMessage(_settings.FromAddress, message.To, message.Subject, message.TextBody)
        {
            BodyEncoding = Encoding.UTF8
        };

        if (!string.IsNullOrWhiteSpace(message.HtmlBody))
        {
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(
                message.HtmlBody, Encoding.UTF8, MediaTypeNames.Text.Html));
        }

        // Without this the built-in client waits up to 100 seconds on a server
        // that accepts the connection and then says nothing.
        using var client = new SmtpClient(_settings.Host, _settings.Port)
        {
            Timeout = Math.Clamp(_settings.TimeoutSeconds, 2, 60) * 1000,
            EnableSsl = _settings.EnableSsl,
            Credentials = string.IsNullOrWhiteSpace(_settings.UserName)
                ? CredentialCache.DefaultNetworkCredentials
                : new NetworkCredential(_settings.UserName, _settings.Password)
        };

        await client.SendMailAsync(mail);

        return Succeeded(message);
    }

    private async Task<ServiceResult> SendWithResendAsync(EmailMessage message)
    {
        if (string.IsNullOrWhiteSpace(_settings.ApiKey) || string.IsNullOrWhiteSpace(_settings.FromAddress))
        {
            _logger.LogWarning("Email provider 'resend' is enabled but ApiKey or FromAddress is missing.");
            return ServiceResult.Fail("Email is enabled but the Resend API key or sender address is missing.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails")
        {
            Content = JsonContent(new
            {
                from = _settings.FromAddress,
                to = new[] { message.To },
                subject = message.Subject,
                text = message.TextBody,
                html = message.HtmlBody ?? message.TextBody
            })
        };

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.ApiKey);

        return await PostAsync(request, message);
    }

    private async Task<ServiceResult> SendWithBrevoAsync(EmailMessage message)
    {
        if (string.IsNullOrWhiteSpace(_settings.ApiKey) || string.IsNullOrWhiteSpace(_settings.FromAddress))
        {
            _logger.LogWarning("Email provider 'brevo' is enabled but ApiKey or FromAddress is missing.");
            return ServiceResult.Fail("Email is enabled but the Brevo API key or sender address is missing.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email")
        {
            Content = JsonContent(new
            {
                sender = new { email = _settings.FromAddress, name = _settings.FromName },
                to = new[] { new { email = message.To } },
                subject = message.Subject,
                textContent = message.TextBody,
                htmlContent = message.HtmlBody ?? message.TextBody
            })
        };

        request.Headers.TryAddWithoutValidation("api-key", _settings.ApiKey);

        return await PostAsync(request, message);
    }

    private async Task<ServiceResult> PostAsync(HttpRequestMessage request, EmailMessage message)
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.SendAsync(request);
        var payload = await response.Content.ReadAsStringAsync();

        if (response.IsSuccessStatusCode)
        {
            return Succeeded(message);
        }

        // The provider's error body is the only clue to a rejected sender
        // domain or a bad key, so it goes to the log rather than the visitor.
        _logger.LogWarning(
            "Provider rejected '{Subject}' for {Recipient}: {Status} {Payload}",
            message.Subject, message.To, (int)response.StatusCode,
            payload.Length > 500 ? payload[..500] : payload);

        return ServiceResult.Fail("The email provider rejected the message.");
    }

    private ServiceResult Succeeded(EmailMessage message)
    {
        _logger.LogInformation("Sent '{Subject}' to {Recipient}.", message.Subject, message.To);
        return ServiceResult.Ok("Message sent.");
    }

    private static StringContent JsonContent(object value) =>
        new(JsonSerializer.Serialize(value), Encoding.UTF8, MediaTypeNames.Application.Json);
}
