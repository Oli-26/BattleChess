using ChessArena.Core.Arena;
using ChessArena.Core.Persistence;
using ChessArena.Core.Services;
using ChessArena.Web.Components;
using ChessArena.Web.Hubs;
using ChessArena.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace ChessArena.Web;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddRazorComponents()
            .AddInteractiveServerComponents();

        builder.Services.AddSignalR();

        // EF Core is typically scoped, but our store lives as a singleton for
        // simplicity — so register the context as a singleton too. Works fine
        // for single-node use; revisit when we go multi-node.
        var dbPath = Path.Combine(AppContext.BaseDirectory, "arena.db");
        builder.Services.AddDbContext<ArenaDbContext>(
            opts => opts.UseSqlite($"Data Source={dbPath}"),
            ServiceLifetime.Singleton,
            ServiceLifetime.Singleton);

        builder.Services.AddSingleton<SqliteArenaStore>();
        builder.Services.AddSingleton<IArenaStore>(sp => sp.GetRequiredService<SqliteArenaStore>());

        builder.Services.AddSingleton<LadderSettings>();
        builder.Services.AddSingleton<IMatchBroadcaster, SignalRMatchBroadcaster>();
        builder.Services.AddSingleton<IBotRunnerFactory, BotRunnerFactory>();
        builder.Services.AddSingleton<IMatchQueue, ChannelMatchQueue>();
        builder.Services.AddSingleton<ITournamentService, TournamentService>();
        builder.Services.AddHostedService<ArbiterMatchLoop>();

        var app = builder.Build();

        // Create schema + seed demo bots on first boot.
        app.Services.GetRequiredService<SqliteArenaStore>().EnsureInitialized();

        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Error");
            app.UseHsts();
        }

        app.UseHttpsRedirection();

        app.UseStaticFiles();
        app.UseAntiforgery();

        app.MapRazorComponents<App>()
            .AddInteractiveServerRenderMode();

        app.MapHub<MatchHub>("/hubs/match");

        // PGN download for any finished (or in-progress) match.
        app.MapGet("/matches/{id:guid}.pgn", (Guid id, IArenaStore store) =>
        {
            var match = store.GetMatch(id);
            if (match is null) return Results.NotFound();
            var pgn = PgnExporter.ToPgn(match);
            var safeName = $"{match.WhiteBotName}-vs-{match.BlackBotName}-{match.StartedAt:yyyyMMdd-HHmmss}.pgn";
            return Results.File(System.Text.Encoding.UTF8.GetBytes(pgn),
                contentType: "application/x-chess-pgn",
                fileDownloadName: safeName);
        });

        app.Run();
    }
}
