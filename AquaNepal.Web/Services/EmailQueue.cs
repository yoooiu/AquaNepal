using System.Threading.Channels;

namespace AquaNepal.Web.Services;

/// <summary>
/// Holds messages until the response has gone out. A confirmation is queued,
/// never awaited while the visitor waits, so a slow mail server cannot hold up
/// an order page.
/// </summary>
public interface IEmailQueue
{
    void Enqueue(EmailMessage message);

    IAsyncEnumerable<EmailMessage> ReadAllAsync(CancellationToken cancellationToken);
}

/// <summary>
/// A bounded in-memory queue. It is deliberately small: email is a courtesy, and
/// a mail outage must never grow without limit inside the web process. Messages
/// still waiting when the process stops are lost; the order itself is already
/// saved, and staff see it in the admin area.
/// </summary>
public class EmailQueue : IEmailQueue
{
    private const int Capacity = 100;

    private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(
        new BoundedChannelOptions(Capacity)
        {
            SingleReader = true,
            FullMode = BoundedChannelFullMode.Wait
        });

    private readonly ILogger<EmailQueue> _logger;

    public EmailQueue(ILogger<EmailQueue> logger)
    {
        _logger = logger;
    }

    public void Enqueue(EmailMessage message)
    {
        if (_channel.Writer.TryWrite(message))
        {
            return;
        }

        _logger.LogWarning(
            "The email queue is full; '{Subject}' for {Recipient} was dropped.",
            message.Subject, message.To);
    }

    public IAsyncEnumerable<EmailMessage> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
