using ChessArena.Core.Models;

namespace ChessArena.Core.Persistence;

// Seed data moved out of InMemoryArenaStore so any IArenaStore impl can call it.
public static class DemoBotSeed
{
    public static IReadOnlyList<Bot> AllDemoBots()
    {
        var bots = new List<Bot>
        {
            New("RandoBot", "random", "Plays a random legal move."),
            New("GreedyGus", "greedy-material", "Always grabs the highest-value capture available."),
            New("CheckSeeker", "check-aggressor", "Prefers moves that give check or mate."),
            New("Minimax", "minimax2", "Iterative-deepening alpha-beta minimax. Searches deeper the more think time it gets."),
            New("PawnStorm", "pawn-storm", "Pushes pawns relentlessly."),
            New("Centralizer", "centralizer", "Occupies the centre with every piece."),
            New("EdgeRunner", "edge-runner", "Sends pieces to the edge. Usually loses, occasionally surprises."),
            New("Developer", "developer", "Plays classical opening principles: minor pieces out, castle early."),
            New("QueenLover", "queen-lover", "Moves the queen whenever possible, even at great cost."),
            New("KnightJumper", "knight-jumper", "Moves a knight on every turn if legal."),
            New("Swapper", "swapper", "Loves trades. Seeks equal-value exchanges relentlessly."),
            New("Defender", "defender", "Avoids hanging pieces. Passive but solid."),
            New("MobilityRestrictor", "mobility-restrictor", "Picks moves that starve the opponent of replies."),
            New("KingHunter", "king-hunter", "Closes distance to the enemy king every move."),

            // Stronger reference engines.
            New("MinimaxPst", "minimax-pst", "Iterative-deepening alpha-beta with material + piece-square tables."),
            New("MinimaxFull", "minimax-full", "PSTs plus mobility, king safety, pawn structure (doubled / isolated / passed)."),
            New("MinimaxBook", "minimax-pst-book", "MinimaxPst with an in-memory opening book — diversifies openings between rematches."),
            New("MinimaxFullBook", "minimax-full-book", "MinimaxFull with the same opening book."),
            New("MCTS", "mcts", "Monte Carlo Tree Search with UCB1 selection and random rollouts."),
        };
        return bots;
    }

    public static Bot StockfishDockerBot() => new()
    {
        Name = "Stockfish",
        Owner = "demo",
        Description = "Real UCI engine running inside the Docker sandbox. " +
                      "Requires a locally-built chessarena/stockfish image.",
        Mode = SubmissionMode.ServerHosted,
        DockerImage = "chessarena/stockfish:latest",
    };

    private static Bot New(string name, string key, string desc) => new()
    {
        Name = name,
        Owner = "demo",
        Description = desc,
        Mode = SubmissionMode.ServerHosted,
        StrategyKey = key,
    };
}
