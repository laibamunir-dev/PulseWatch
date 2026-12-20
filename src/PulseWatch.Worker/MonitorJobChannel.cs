using System.Threading.Channels;

namespace PulseWatch.Worker;

public sealed class MonitorJobChannel
{
    private readonly Channel<Guid> _channel;

    public MonitorJobChannel()
    {
        var options = new BoundedChannelOptions(capacity: 500)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = false,
            SingleWriter = true
        };

        _channel = Channel.CreateBounded<Guid>(options);
    }

    public ValueTask EnqueueAsync(Guid monitorId, CancellationToken ct) =>
        _channel.Writer.WriteAsync(monitorId, ct);

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken ct) =>
        _channel.Reader.ReadAllAsync(ct);
}
