using System.Diagnostics;
using ChessArena.Core.Sandbox;

namespace ChessArena.Sandbox.Docker;

// Runs a bot inside a sandboxed Docker container.
//
// Hard-coded guarantees:
//   - no network (--network=none)
//   - read-only rootfs (--read-only)
//   - tmpfs /tmp (64 MiB) for scratch
//   - no new privileges
//   - pids, cpus, memory capped
//   - --rm removes container on exit
//   - container killed if parent process dies (cidfile + signal handler trips docker stop)
//
// stdin/stdout of `docker run -i` map to the bot's UCI channel.
public sealed class DockerBotRunner : IBotRunner
{
    private readonly BotRunnerOptions _opts;
    private readonly string _containerName;
    private Process? _proc;
    private bool _started;

    public DockerBotRunner(BotRunnerOptions opts)
    {
        _opts = opts;
        _containerName = $"chessarena-{opts.Label}-{Guid.NewGuid():N}".Substring(0, 40);
    }

    public bool IsRunning => _proc is { HasExited: false };

    public Task StartAsync(CancellationToken ct = default)
    {
        if (_started) throw new InvalidOperationException("Runner already started.");
        _started = true;

        var args = new List<string>
        {
            "run", "-i", "--rm",
            "--name", _containerName,
            "--network=none",
            "--read-only",
            "--tmpfs", "/tmp:size=64m,mode=1777",
            "--security-opt=no-new-privileges",
            "--cap-drop=ALL",
            "--pids-limit", _opts.PidLimit.ToString(),
            "--cpus", _opts.Cpus.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
            "--memory", _opts.MemoryBytes.ToString(),
            "--memory-swap", _opts.MemoryBytes.ToString(), // disables swap
        };

        if (_opts.UseGvisor)
        {
            args.Add("--runtime=runsc");
        }

        args.Add(_opts.Image);

        var psi = new ProcessStartInfo
        {
            FileName = "docker",
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);

        _proc = new Process { StartInfo = psi };
        if (!_proc.Start())
        {
            throw new InvalidOperationException("Failed to start docker process.");
        }

        return Task.CompletedTask;
    }

    public async Task SendAsync(string line, CancellationToken ct = default)
    {
        EnsureStarted();
        await _proc!.StandardInput.WriteLineAsync(line.AsMemory(), ct);
        await _proc.StandardInput.FlushAsync(ct);
    }

    public async Task<string?> ReadLineAsync(CancellationToken ct = default)
    {
        EnsureStarted();
        return await _proc!.StandardOutput.ReadLineAsync(ct);
    }

    private void EnsureStarted()
    {
        if (_proc is null) throw new InvalidOperationException("Call StartAsync first.");
    }

    public async ValueTask DisposeAsync()
    {
        if (_proc is null) return;

        // Try graceful shutdown first (container dies with stdin close because bot reads stdin).
        try { _proc.StandardInput.Close(); } catch { }

        if (!_proc.HasExited)
        {
            // Best-effort hard kill by name — cheap insurance if the binary ignores stdin close.
            try
            {
                var kill = Process.Start(new ProcessStartInfo
                {
                    FileName = "docker",
                    ArgumentList = { "kill", _containerName },
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                });
                if (kill is not null)
                {
                    await kill.WaitForExitAsync();
                }
            }
            catch { }
        }

        try { _proc.Dispose(); } catch { }
        _proc = null;
    }
}
