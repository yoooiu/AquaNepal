using System.Net;
using System.Net.Mail;
using AquaNepal.Web.Models;
using Microsoft.Extensions.Options;

namespace AquaNepal.Web.Services;

/// <summary>
/// Sends a plain-text email. When the Email section is not configured this
/// reports a failure instead of throwing, so public forms still work and the
/// admin can see what is waiting to be sent.
/// </summary>
public interface IEmailSender
{
    Task<ServiceResult> SendAsync(string to, string subject, string body);
}

public class SmtpEmailSender : IEmailSender
{
    private readonly EmailSettings _settings;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<EmailSettings> settings, ILogger<SmtpEmailSender> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<ServiceResult> SendAsync(string to, string subject, string body)
    {
        if (!_settings.Enabled || string.IsNullOrWhiteSpace(_settings.Host) ||
            string.IsNullOrWhiteSpace(_settings.FromAddress))
        {
            _logger.LogInformation(
                "Email is not configured; '{Subject}' for {Recipient} was not sent.", subject, to);
            return ServiceResult.Fail(
                "Email is not configured yet. Add the Email section to appsettings to send messages.");
        }

        try
        {
            using var message = new MailMessage(_settings.FromAddress, to, subject, body);
            using var client = new SmtpClient(_settings.Host, _settings.Port)
            {
                EnableSsl = _settings.EnableSsl,
                Credentials = string.IsNullOrWhiteSpace(_settings.UserName)
                    ? CredentialCache.DefaultNetworkCredentials
                    : new NetworkCredential(_settings.UserName, _settings.Password)
            };

            await client.SendMailAsync(message);
            _logger.LogInformation("Sent '{Subject}' to {Recipient}.", subject, to);
            return ServiceResult.Ok("Message sent.");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not send '{Subject}' to {Recipient}.", subject, to);
            return ServiceResult.Fail("The email could not be sent. Check the Email settings and try again.");
        }
    }
}
