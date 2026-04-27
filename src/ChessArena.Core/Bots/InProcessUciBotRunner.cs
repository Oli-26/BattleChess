using System.Threading.Channels;
using Chess;
using ChessArena.Core.Sandbox;

namespace ChessArena.Core.Bots;

// IBotRunner that runs an IChessStrategy in-process behind the UCI protocol.
// Arbiter can't tell the difference from a Docker-hosted bot — same interface.
//
// Supported UCI subset:
//   uci             -> id name ..., id author ..., uciok
//   isready         -> readyok
//   ucinewgame      -> (reset internal board)
//   position startpos [moves <uci> ...]
//   position fen <fen> [moves <uci> ...]
//   go [movetime N] [wtime N btime N winc N binc N]  -> bestmove <uci>
//   quit            -> EOF
public sealed class InProcessUciBotRunner : IBotRunner
{
    private readonly IChessStrategy _strategy;
    private readonly Channel<string> _in = Channel.CreateUnbounded<string>();
    private readonly Channel<string> _out = Channel.CreateUnbounded<string>();
    private readonly CancellationTokenSource _cts = new();
    private Task? _loop;
    private ChessBoard _board = new();

    public InProcessUciBotRunner(IChessStrategy strategy)
    {
        _strategy = strategy;
    }

    public bool IsRunning => _loop is { IsCompleted: false };

    public Task StartAsync(CancellationToken ct = default)
    {
        _loop = Task.Run(() => RunLoopAsync(_cts.Token), _cts.Token);
        return Task.CompletedTask;
    }

    public async Task SendAsync(string line, CancellationToken ct = default)
    {
        await _in.Writer.WriteAsync(line, ct);
    }

    public async Task<string?> ReadLineAsync(CancellationToken ct = default)
    {
        try
        {
            return await _out.Reader.ReadAsync(ct);
        }
        catch (ChannelClosedException)
        {
            return null;
        }
    }

    private async Task RunLoopAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var raw in _in.Reader.ReadAllAsync(ct))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;

                if (line == "uci")
                {
                    await Emit($"id name ChessArena-{_strategy.Name}");
                    await Emit("id author ChessArena");
                    await Emit("uciok");
                }
                else if (line == "isready")
                {
                    await Emit("readyok");
                }
                else if (line == "ucinewgame")
                {
                    _board = new ChessBoard();
                }
                else if (line.StartsWith("position"))
                {
                    HandlePosition(line);
                }
                else if (line.StartsWith("go"))
                {
                    // Run the strategy on a background thread so its budget
                    // (potentially seconds) doesn't block the UCI command loop
                    // and so `ct` really does fire in wall-clock time.
                    var budget = ParseMovetime(line);
                    _ = Task.Run(() => HandleGo(budget), ct);
                }
                else if (line == "quit")
                {
                    break;
                }
                // unknown commands ignored, matching UCI spec
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            _out.Writer.TryComplete();
        }
    }

    private void HandlePosition(string line)
    {
        // "position startpos [moves ...]"  or  "position fen <6 tokens> [moves ...]"
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var i = 1;
        if (i >= parts.Length) return;

        if (parts[i] == "startpos")
        {
            _board = new ChessBoard();
            i++;
        }
        else if (parts[i] == "fen")
        {
            i++;
            if (parts.Length - i < 6) return;
            var fen = string.Join(' ', parts.Skip(i).Take(6));
            _board = ChessBoard.LoadFromFen(fen);
            i += 6;
        }

        if (i < parts.Length && parts[i] == "moves")
        {
            i++;
            while (i < parts.Length)
            {
                var mv = UciConvert.Resolve(_board, parts[i]);
                if (mv is null) break; // illegal — stop applying; arbiter will catch it
                _board.Move(mv);
                i++;
            }
        }
    }

    private void HandleGo(TimeSpan budget)
    {
        if (_board.IsEndGame)
        {
            _ = Emit("bestmove 0000");
            return;
        }

        // Strategy-visible CT fires when the compute budget runs out.
        // We also link to the runner's overall CT so Dispose cancels mid-search.
        using var budgetCts = new CancellationTokenSource(budget);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            budgetCts.Token, _cts.Token);

        Move chosen;
        try
        {
            // Strategy may call emitInfo from any thread; route through the
            // same output channel as bestmove so ordering is preserved.
            void EmitInfo(string info) => _ = Emit(info);
            chosen = _strategy.PickMove(_board, budget, linked.Token, EmitInfo);
        }
        catch
        {
            _ = Emit("bestmove 0000");
            return;
        }

        _ = Emit($"bestmove {UciConvert.ToUci(chosen)}");
    }

    // Parse `go [movetime N] [wtime A btime B ...]`. Falls back to 500ms.
    private static TimeSpan ParseMovetime(string goLine)
    {
        var tokens = goLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 1; i < tokens.Length - 1; i++)
        {
            if (tokens[i] == "movetime" && int.TryParse(tokens[i + 1], out var ms) && ms > 0)
                return TimeSpan.FromMilliseconds(ms);
        }
        return TimeSpan.FromMilliseconds(500);
    }

    private ValueTask Emit(string line) => _out.Writer.WriteAsync(line);

    public async ValueTask DisposeAsync()
    {
        try { _cts.Cancel(); } catch { }
        _in.Writer.TryComplete();
        if (_loop is not null)
        {
            try { await _loop; } catch { }
        }
        _cts.Dispose();
    }
}
