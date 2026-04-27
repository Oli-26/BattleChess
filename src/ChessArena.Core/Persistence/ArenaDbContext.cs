using System.Text.Json;
using ChessArena.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace ChessArena.Core.Persistence;

public class ArenaDbContext : DbContext
{
    public DbSet<Bot> Bots => Set<Bot>();
    public DbSet<Match> Matches => Set<Match>();
    public DbSet<Tournament> Tournaments => Set<Tournament>();

    public ArenaDbContext(DbContextOptions<ArenaDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.Entity<Bot>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(64).IsRequired();
            b.Property(x => x.Owner).HasMaxLength(64).IsRequired();
            b.Property(x => x.Description).HasMaxLength(512);
            b.Property(x => x.DockerImage).HasMaxLength(256);
            b.Property(x => x.StrategyKey).HasMaxLength(64);
            b.Property(x => x.AttestationPublicKey).HasMaxLength(2048);
            b.Property(x => x.TeeVendor).HasMaxLength(32);
        });

        mb.Entity<Match>(m =>
        {
            m.HasKey(x => x.Id);
            m.Property(x => x.WhiteBotName).HasMaxLength(64);
            m.Property(x => x.BlackBotName).HasMaxLength(64);
            m.Property(x => x.TerminationReason).HasMaxLength(128);

            // Moves list → JSON column. Avoids an extra table and keeps match
            // rows self-contained.
            var jsonOpts = new JsonSerializerOptions();
            m.Property(x => x.Moves)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, jsonOpts),
                    v => JsonSerializer.Deserialize<List<string>>(v, jsonOpts) ?? new List<string>())
                .Metadata.SetValueComparer(new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<List<string>>(
                    (a, b) => (a ?? new()).SequenceEqual(b ?? new()),
                    c => c == null ? 0 : c.Aggregate(0, (h, s) => HashCode.Combine(h, s.GetHashCode())),
                    c => c == null ? new List<string>() : c.ToList()));

            m.HasIndex(x => x.StartedAt);
        });

        mb.Entity<Tournament>(t =>
        {
            t.HasKey(x => x.Id);
            t.Property(x => x.Name).HasMaxLength(80).IsRequired();

            var jsonOpts = new JsonSerializerOptions();

            t.Property(x => x.BotIds)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, jsonOpts),
                    v => JsonSerializer.Deserialize<List<Guid>>(v, jsonOpts) ?? new List<Guid>())
                .Metadata.SetValueComparer(new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<List<Guid>>(
                    (a, b) => (a ?? new()).SequenceEqual(b ?? new()),
                    c => c == null ? 0 : c.Aggregate(0, (h, g) => HashCode.Combine(h, g.GetHashCode())),
                    c => c == null ? new List<Guid>() : c.ToList()));

            t.Property(x => x.Pairings)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, jsonOpts),
                    v => JsonSerializer.Deserialize<List<TournamentPairing>>(v, jsonOpts) ?? new List<TournamentPairing>())
                .Metadata.SetValueComparer(new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<List<TournamentPairing>>(
                    (a, b) => ReferenceEquals(a, b),
                    c => c == null ? 0 : c.Count.GetHashCode(),
                    c => c == null ? new List<TournamentPairing>() : c.ToList()));
        });
    }
}
