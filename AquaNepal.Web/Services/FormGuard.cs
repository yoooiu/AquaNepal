using System.Globalization;
using System.Security.Cryptography;
using AquaNepal.Web.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace AquaNepal.Web.Services;

/// <summary>
/// A tamper-proof "this form was rendered at" token. It is protected with the
/// application's data-protection keys, so a visitor cannot edit the timestamp
/// and a script cannot invent one. The guard only ever rejects: a missing or
/// malformed token is treated as a bot, while a slow visitor is always allowed.
/// </summary>
public interface IFormGuard
{
    /// <summary>Renders a token for the form that is about to be shown.</summary>
    string CreateToken();

    /// <summary>Checks a posted token. Returns the reason when it is not acceptable.</summary>
    FormGuardResult Validate(string? token);
}

public readonly record struct FormGuardResult(bool IsValid, string? Reason)
{
    public static FormGuardResult Ok() => new(true, null);

    public static FormGuardResult Reject(string reason) => new(false, reason);
}

public class FormGuard : IFormGuard
{
    private const string Purpose = "AquaNepal.FormGuard.v1";

    private readonly IDataProtector _protector;
    private readonly AntiSpamSettings _settings;
    private readonly ILogger<FormGuard> _logger;

    public FormGuard(
        IDataProtectionProvider protection,
        IOptions<AntiSpamSettings> settings,
        ILogger<FormGuard> logger)
    {
        _protector = protection.CreateProtector(Purpose);
        _settings = settings.Value;
        _logger = logger;
    }

    public string CreateToken()
    {
        var issuedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            .ToString(CultureInfo.InvariantCulture);

        return _protector.Protect(issuedAt);
    }

    public FormGuardResult Validate(string? token)
    {
        if (!_settings.Enabled)
        {
            return FormGuardResult.Ok();
        }

        if (string.IsNullOrWhiteSpace(token))
        {
            return FormGuardResult.Reject("The form was submitted without its token.");
        }

        long issuedAt;

        try
        {
            var payload = _protector.Unprotect(token);

            if (!long.TryParse(payload, NumberStyles.Integer, CultureInfo.InvariantCulture, out issuedAt))
            {
                return FormGuardResult.Reject("The form token could not be read.");
            }
        }
        catch (CryptographicException)
        {
            return FormGuardResult.Reject("The form token was not issued by this site.");
        }
        catch (FormatException)
        {
            return FormGuardResult.Reject("The form token was malformed.");
        }

        var age = TimeSpan.FromMilliseconds(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - issuedAt);

        if (age < TimeSpan.FromSeconds(_settings.MinSubmitSeconds))
        {
            return FormGuardResult.Reject($"The form was submitted after {age.TotalSeconds:F1}s.");
        }

        if (age > TimeSpan.FromMinutes(_settings.MaxAgeMinutes))
        {
            return FormGuardResult.Reject("The form was left open for too long.");
        }

        _logger.LogDebug("Form guard accepted a submission aged {Age}.", age);

        return FormGuardResult.Ok();
    }
}
