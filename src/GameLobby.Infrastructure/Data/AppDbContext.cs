using GameLobby.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace GameLobby.Infrastructure.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Player> Players => Set<Player>();
    public DbSet<PlayerStats> PlayerStats => Set<PlayerStats>();
    public DbSet<Lobby> Lobbies => Set<Lobby>();
    public DbSet<LobbyPlayer> LobbyPlayers => Set<LobbyPlayer>();
    public DbSet<GameSession> GameSessions => Set<GameSession>();
    public DbSet<MatchResult> MatchResults => Set<MatchResult>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Player>(e =>
        {
            e.HasKey(p => p.Id);
            e.Property(p => p.Username).IsRequired().HasMaxLength(40);
            e.Property(p => p.Email).IsRequired().HasMaxLength(160);
            e.Property(p => p.Region).HasMaxLength(40);
            e.Property(p => p.AvatarUrl).HasMaxLength(500);
            e.HasIndex(p => p.Username).IsUnique();
            e.HasIndex(p => p.Email).IsUnique();
            e.HasIndex(p => p.Elo);
            e.HasOne(p => p.Stats)
                .WithOne(s => s.Player)
                .HasForeignKey<PlayerStats>(s => s.PlayerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PlayerStats>(e =>
        {
            e.HasKey(s => s.Id);
            e.Ignore(s => s.GamesPlayed);
            e.Ignore(s => s.WinRate);
            e.Ignore(s => s.KillDeathRatio);
        });

        b.Entity<Lobby>(e =>
        {
            e.HasKey(l => l.Id);
            e.Property(l => l.Mode).HasMaxLength(40);
            e.Property(l => l.Region).HasMaxLength(40);
            e.HasMany(l => l.Players)
                .WithOne(p => p.Lobby)
                .HasForeignKey(p => p.LobbyId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(l => l.Session)
                .WithOne(s => s.Lobby)
                .HasForeignKey<GameSession>(s => s.LobbyId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<LobbyPlayer>(e =>
        {
            e.HasKey(p => p.Id);
            e.Property(p => p.Username).HasMaxLength(40);
            e.HasIndex(p => new { p.LobbyId, p.PlayerId }).IsUnique();
        });

        b.Entity<GameSession>(e =>
        {
            e.HasKey(s => s.Id);
            e.Property(s => s.JoinCode).IsRequired().HasMaxLength(12);
            e.HasIndex(s => s.JoinCode).IsUnique();
            e.HasMany(s => s.Results)
                .WithOne(r => r.Session)
                .HasForeignKey(r => r.SessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<MatchResult>(e =>
        {
            e.HasKey(r => r.Id);
            e.HasIndex(r => new { r.SessionId, r.PlayerId }).IsUnique();
        });
    }
}
