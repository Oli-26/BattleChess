using System.Threading.Channels;

namespace ChessArena.Core.Arena;

public class ChannelMatchQueue : IMatchQueue
{
    private readonly Channel<MatchRequest> _ch = Channel.CreateUnbounded<MatchRequest>();
    private int _count;

    public int Count => Volatile.Read(ref _count);

    public async Task EnqueueAsync(MatchRequest request, CancellationToken ct = default)
    {
        await _ch.Writer.WriteAsync(request, ct);
        Interlocked.Increment(ref _count);
    }

    public async Task<MatchRequest?> DequeueAsync(CancellationToken ct = default)
    {
        try
        {
            var req = await _ch.Reader.ReadAsync(ct);
            Interlocked.Decrement(ref _count);
            return req;
        }
        catch (ChannelClosedException) { return null; }
    }

    // Non-blocking peek-and-take used by the arbiter loop between random matches.
    public bool TryDequeue(out MatchRequest? request)
    {
        if (_ch.Reader.TryRead(out var r))
        {
            Interlocked.Decrement(ref _count);
            request = r;
            return true;
        }
        request = null;
        return false;
    }
}
