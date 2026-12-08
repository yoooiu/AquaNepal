using AquaNepal.Web.Models;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AquaNepal.Tests.Services;

public class FormGuardTests
{
    private static FormGuard Create(int minSubmitSeconds = 3, int maxAgeMinutes = 120) =>
        new(
            new EphemeralDataProtectionProvider(),
            Options.Create(new AntiSpamSettings
            {
                Enabled = true,
                MinSubmitSeconds = minSubmitSeconds,
                MaxAgeMinutes = maxAgeMinutes
            }),
            NullLogger<FormGuard>.Instance);

    [Fact]
    public void A_token_from_a_different_key_ring_is_rejected()
    {
        var guard = Create(minSubmitSeconds: 0);
        var foreignToken = guard.CreateToken();

        var other = Create(minSubmitSeconds: 0);
        var result = other.Validate(foreignToken);

        Assert.False(result.IsValid);
        Assert.Equal("The form token was not issued by this site.", result.Reason);
    }

    [Fact]
    public void A_missing_token_is_rejected()
    {
        var result = Create().Validate(null);

        Assert.False(result.IsValid);
        Assert.Contains("without its token", result.Reason);
    }

    [Fact]
    public void A_form_submitted_too_quickly_is_rejected()
    {
        // Ten seconds required, submitted immediately.
        var guard = Create(minSubmitSeconds: 10);
        var result = guard.Validate(guard.CreateToken());

        Assert.False(result.IsValid);
        Assert.Contains("submitted after", result.Reason);
    }

    [Fact]
    public void A_form_that_waited_long_enough_is_accepted()
    {
        var guard = Create(minSubmitSeconds: 0);

        var result = guard.Validate(guard.CreateToken());

        Assert.True(result.IsValid);
    }

    [Fact]
    public void A_stale_token_is_rejected()
    {
        var guard = Create(minSubmitSeconds: 0, maxAgeMinutes: 0);
        var result = guard.Validate(guard.CreateToken());

        Assert.False(result.IsValid);
        Assert.Equal("The form was left open for too long.", result.Reason);
    }

    [Fact]
    public void A_tampered_token_is_rejected()
    {
        var guard = Create(minSubmitSeconds: 0);
        var token = guard.CreateToken();
        var tampered = token[..^2] + (token.EndsWith("AA") ? "BB" : "AA");

        Assert.False(guard.Validate(tampered).IsValid);
    }

    [Fact]
    public void The_guard_can_be_switched_off_entirely()
    {
        var guard = new FormGuard(
            new EphemeralDataProtectionProvider(),
            Options.Create(new AntiSpamSettings { Enabled = false }),
            NullLogger<FormGuard>.Instance);

        Assert.True(guard.Validate(null).IsValid);
    }
}
