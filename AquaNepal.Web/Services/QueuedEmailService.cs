namespace AquaNepal.Web.Services;

/// <summary>
/// Drains <see cref="IEmailQueue"/> on a background thread, one message at a time,
/// so the visitor's order page returns as soon as the order is saved. A failure is
/// logged with the provider's reason and then forgotten; the order stays saved.
/// </summary>
public class QueuedEmailService : BackgroundService
{
    private readonly IEmailQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<QueuedEmailService> _logger;

    public QueuedEmailService(
        IEmailQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<QueuedEmailService> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var message in _queue.ReadAllAsync(stoppingToken))
            {
                await SendAsync(message, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown: whatever is still queued is lost with the process.
        }
    }

    private async Task SendAsync(EmailMessage message, CancellationToken stoppingToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
            var result = await sender.SendAsync(message);

            if (!result.Succeeded)
            {
                _logger.LogInformation(
                    "'{Subject}' for {Recipient} was not sent: {Reason}",
                    message.Subject, message.To, result.Message);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not send '{Subject}' to {Recipient}.", message.Subject, message.To);
        }
    }
}
