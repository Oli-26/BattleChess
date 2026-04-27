namespace ChessArena.Core.Models;

public class Bot
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Owner { get; set; } = "";
    public string Description { get; set; } = "";
    public SubmissionMode Mode { get; set; }

    // Server-hosted: user-supplied Docker image ref (registry/image:tag)
    public string? DockerImage { get; set; }

    // TEE-local: public key used to verify attestation quotes
    public string? AttestationPublicKey { get; set; }
    public string? TeeVendor { get; set; } // e.g. "AMD-SEV-SNP", "AWS-Nitro", "Intel-TDX"

    // In-process demo bot: a strategy key registered with InProcessStrategyRegistry.
    // When set, the runner factory builds an InProcessUciBotRunner instead of DockerBotRunner.
    public string? StrategyKey { get; set; }

    public int Elo { get; set; } = 1200;
    public int Wins { get; set; }
    public int Losses { get; set; }
    public int Draws { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Cumulative compute used across all matches. Enables "Elo per ms" and
    // "Elo per million nodes" rankings — core to the "least compute wins" thesis.
    public long TotalThinkMs { get; set; }
    public long TotalNodes { get; set; }

    // Version chain: a "v2" bot is a fresh row with ParentBotId = v1.Id.
    // Old version's match history stays attached to its own Id; the new one
    // starts fresh but inherits Elo so authors don't grind back from 1200.
    public int Version { get; set; } = 1;
    public Guid? ParentBotId { get; set; }
}
