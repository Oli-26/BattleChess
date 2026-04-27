namespace ChessArena.Core.Sandbox;

// Speaks UCI with a single bot process running inside a sandbox.
// Disposing the runner must tear down the underlying container/process.
public interface IBotRunner : IAsyncDisposable
{
    Task StartAsync(CancellationToken ct = default);

    // Send a UCI command line. Newline appended by impl.
    Task SendAsync(string line, CancellationToken ct = default);

    // Read next line from bot stdout. Returns null on EOF.
    Task<string?> ReadLineAsync(CancellationToken ct = default);

    // Signal whether the bot process is still alive.
    bool IsRunning { get; }
}
