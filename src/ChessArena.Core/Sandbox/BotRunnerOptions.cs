namespace ChessArena.Core.Sandbox;

public record BotRunnerOptions
{
    // Reference to the bot binary. For Docker this is the image tag.
    public required string Image { get; init; }

    // Hard resource limits enforced by the sandbox.
    public double Cpus { get; init; } = 1.0;
    public long MemoryBytes { get; init; } = 512L * 1024 * 1024; // 512 MiB
    public int PidLimit { get; init; } = 64;

    // Wall-clock before the runner force-kills the process.
    public TimeSpan StartupTimeout { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan HardKillAfter { get; init; } = TimeSpan.FromMinutes(10);

    // When true, use gVisor (runsc) as the runtime. Falls back to default if unavailable.
    public bool UseGvisor { get; init; } = false;

    // Opaque tag for logs / metrics.
    public string Label { get; init; } = "bot";
}
