using ChessArena.Core.Models;
using ChessArena.Core.Sandbox;

namespace ChessArena.Core.Arena;

// Resolves a Bot to an IBotRunner. In-process strategies are built from the
// StrategyRegistry; server-hosted bots with a Docker image get DockerBotRunner;
// TEE bots (not yet wired) throw NotImplemented for now.
public interface IBotRunnerFactory
{
    IBotRunner Create(Bot bot);
}
