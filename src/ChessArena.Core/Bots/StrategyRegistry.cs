using ChessArena.Core.Bots.Endgame;
using ChessArena.Core.Bots.OpeningBook;
using ChessArena.Core.Bots.Strategies;

namespace ChessArena.Core.Bots;

// Maps StrategyKey (stored on Bot) to a fresh strategy instance for a new match.
// Strategies should be lightweight to construct; new instance per match keeps
// any internal state (RNG, transposition table) match-scoped.
public static class StrategyRegistry
{
    private static readonly IOpeningBook _book = new InMemoryOpeningBook();
    private static readonly IEndgameTablebase _tb = new NoOpEndgameTablebase();

    private static readonly Dictionary<string, Func<IChessStrategy>> _factories = new(StringComparer.OrdinalIgnoreCase)
    {
        ["random"] = () => new RandomStrategy(),
        ["greedy-material"] = () => new GreedyMaterialStrategy(),
        ["check-aggressor"] = () => new CheckAggressorStrategy(),
        ["minimax2"] = () => new MinimaxStrategy(),
        ["pawn-storm"] = () => new PawnStormStrategy(),
        ["centralizer"] = () => new CentralizerStrategy(),
        ["edge-runner"] = () => new EdgeRunnerStrategy(),
        ["developer"] = () => new DeveloperStrategy(),
        ["queen-lover"] = () => new QueenLoverStrategy(),
        ["knight-jumper"] = () => new KnightJumperStrategy(),
        ["swapper"] = () => new SwapperStrategy(),
        ["defender"] = () => new DefenderStrategy(),
        ["mobility-restrictor"] = () => new MobilityRestrictorStrategy(),
        ["king-hunter"] = () => new KingHunterStrategy(),

        // PST-only minimax — same search as `minimax2`, richer eval (#9).
        ["minimax-pst"] = () => new MinimaxPstStrategy("MinimaxPst", EvalAdvanced.Mode.PstOnly, _tb),

        // Full positional eval: PSTs + mobility + king safety + pawn structure (#13).
        ["minimax-full"] = () => new MinimaxPstStrategy("MinimaxFull", EvalAdvanced.Mode.Full, _tb),

        // Same engines but bypass the search for first ~3-10 plies via the
        // in-memory opening book (#10) — diversifies openings between repeat
        // matches.
        ["minimax-pst-book"] = () => new BookStrategy(
            new MinimaxPstStrategy("MinimaxPst", EvalAdvanced.Mode.PstOnly, _tb), _book, "MinimaxPst+Book"),
        ["minimax-full-book"] = () => new BookStrategy(
            new MinimaxPstStrategy("MinimaxFull", EvalAdvanced.Mode.Full, _tb), _book, "MinimaxFull+Book"),

        // Monte Carlo Tree Search with random rollouts (#11).
        ["mcts"] = () => new MctsStrategy(),
    };

    public static IEnumerable<string> Keys => _factories.Keys;

    public static IChessStrategy Create(string key)
    {
        if (!_factories.TryGetValue(key, out var factory))
            throw new ArgumentException($"Unknown strategy key '{key}'.");
        return factory();
    }

    public static bool IsRegistered(string key) => _factories.ContainsKey(key);
}
