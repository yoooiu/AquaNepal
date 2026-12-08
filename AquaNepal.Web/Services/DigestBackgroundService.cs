using AquaNepal.Web.Models;
using Microsoft.Extensions.Options;

namespace AquaNepal.Web.Services;

/// <summary>
/// Sends the daily digest once, at the configured hour. It runs inside the web
/// process, so it needs no separate scheduler; the trade-off is that a process
/// restart after the send time can send it again, which is why the last sent
/// date is kept in memory and the digest is a single summary rather than alerts.
/// </summary>
public class DigestBackgroundService : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(5);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly DigestSettings _settings;
    private readonly ILogger<DigestBackgroundService> _logger;

    private DateOnly? _lastSentOn;

    public DigestBackgroundService(
        IServiceScopeFactory scopeFactory,
        IOptions<DigestSettings> settings,
        ILogger<DigestBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _settings = settings.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_settings.Enabled)
        {
            _logger.LogInformation("The daily digest is switched off (Digest:Enabled = false).");
            return;
        }

        _logger.LogInformation(
            "Daily digest is on; it will send around {Hour:00}:{Minute:00} {TimeZone}.",
            _settings.Hour, _settings.Minute, _settings.TimeZoneId);

        using var timer = new PeriodicTimer(CheckInterval);

        try
        {
            do
            {
                await TrySendAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
    }

    private async Task TrySendAsync(CancellationToken cancellationToken)
    {
        var local = TimeZoneInfo.ConvertTime(
            DateTimeOffset.UtcNow, DigestClock.Resolve(_settings.TimeZoneId));
        var today = DateOnly.FromDateTime(local.DateTime);

        if (_lastSentOn == today)
        {
            return;
        }

        if (local.Hour < _settings.Hour ||
            (local.Hour == _settings.Hour && local.Minute < _settings.Minute))
        {
            return;
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var digest = scope.ServiceProvider.GetRequiredService<IDailyDigestService>();

            await digest.SendAsync(cancellationToken);

            _lastSentOn = today;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // A digest failure must never take the shop offline, so it is logged
            // and retried on the next tick.
            _logger.LogWarning(ex, "The daily digest could not be sent; it will be retried.");
        }
    }
}
