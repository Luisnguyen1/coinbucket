using System.Threading.Channels;
using CoinBucket.BuildingBlocks.Application.Abstractions.Email;

namespace CoinBucket.BuildingBlocks.Infrastructure.Email;

internal sealed class ChannelEmailQueue : IEmailQueue
{
    private const int Capacity = 1000;

    private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(
        new BoundedChannelOptions(Capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false,
        }
    );

    internal ChannelReader<EmailMessage> Reader => _channel.Reader;

    public ValueTask EnqueueAsync(EmailMessage message, CancellationToken ct) =>
        _channel.Writer.WriteAsync(message, ct);
}
