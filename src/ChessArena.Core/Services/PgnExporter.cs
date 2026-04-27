using Chess;
using ChessArena.Core.Bots;
using ChessArena.Core.Models;

namespace ChessArena.Core.Services;

// Builds standard PGN text from a Match. Replays the stored UCI move list on a
// Gera.Chess ChessBoard, sets terminal state for [Result], adds the seven-tag
// roster headers, and uses ChessBoard.ToPgn() for SAN movetext + headers.
public static class PgnExporter
{
    public static string ToPgn(Match match, string siteName = "ChessArena")
    {
        var board = new ChessBoard();

        foreach (var uci in match.Moves)
        {
            var legal = UciConvert.Resolve(board, uci);
            if (legal is null) break; // bail; partial PGN is still useful
            board.Move(legal);
        }

        // Force terminal state when the match is finished but the move stream
        // ended before the chess library would otherwise detect mate (e.g.
        // resignation, timeout, illegal-move forfeit, max-plies cutoff).
        if (!board.IsEndGame)
        {
            switch (match.Result)
            {
                case MatchResult.WhiteWin:
                    board.Resign(PieceColor.Black);
                    break;
                case MatchResult.BlackWin:
                    board.Resign(PieceColor.White);
                    break;
                case MatchResult.Draw:
                    board.Draw();
                    break;
            }
        }

        board.AddHeader("Event", match.IsCustom ? "ChessArena Custom" : "ChessArena Ladder");
        board.AddHeader("Site", siteName);
        board.AddHeader("Date", match.StartedAt.ToString("yyyy.MM.dd"));
        board.AddHeader("Round", "-");
        board.AddHeader("White", string.IsNullOrWhiteSpace(match.WhiteBotName) ? "?" : match.WhiteBotName);
        board.AddHeader("Black", string.IsNullOrWhiteSpace(match.BlackBotName) ? "?" : match.BlackBotName);
        board.AddHeader("Result", ResultTag(match.Result));
        board.AddHeader("TimeControl", $"{match.MoveTimeMs}ms/move");
        if (!string.IsNullOrEmpty(match.TerminationReason))
            board.AddHeader("Termination", match.TerminationReason);

        return board.ToPgn();
    }

    private static string ResultTag(MatchResult r) => r switch
    {
        MatchResult.WhiteWin => "1-0",
        MatchResult.BlackWin => "0-1",
        MatchResult.Draw => "1/2-1/2",
        _ => "*",
    };
}
