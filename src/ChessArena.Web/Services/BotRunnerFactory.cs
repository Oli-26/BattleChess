using ChessArena.Core.Arena;
using ChessArena.Core.Bots;
using ChessArena.Core.Models;
using ChessArena.Core.Sandbox;
using ChessArena.Sandbox.Docker;

namespace ChessArena.Web.Services;

// Routes a Bot to the right runner:
//   - StrategyKey set -> InProcessUciBotRunner (demo / CI bots)
//   - Server-hosted mode + DockerImage -> DockerBotRunner
//   - TEE mode -> not implemented yet
public class BotRunnerFactory : IBotRunnerFactory
{
    public IBotRunner Create(Bot bot)
    {
        if (!string.IsNullOrEmpty(bot.StrategyKey) && StrategyRegistry.IsRegistered(bot.StrategyKey))
        {
            return new InProcessUciBotRunner(StrategyRegistry.Create(bot.StrategyKey));
        }

        if (bot.Mode == SubmissionMode.ServerHosted && !string.IsNullOrEmpty(bot.DockerImage))
        {
            return new DockerBotRunner(new BotRunnerOptions
            {
                Image = bot.DockerImage,
                Label = Sanitize(bot.Name),
            });
        }

        throw new InvalidOperationException(
            $"Cannot build runner for bot '{bot.Name}': no StrategyKey, DockerImage, or TEE runner available.");
    }

    private static string Sanitize(string s)
    {
        var buf = new char[Math.Min(s.Length, 20)];
        for (var i = 0; i < buf.Length; i++)
        {
            var c = s[i];
            buf[i] = (char.IsLetterOrDigit(c) ? c : '-');
        }
        return new string(buf).ToLowerInvariant();
    }
}
