using GameLobby.Domain.Entities;
using GameLobby.Infrastructure.Data;
using GameLobby.Infrastructure.Redis;
using Microsoft.EntityFrameworkCore;

namespace GameLobby.Api.Services;

public static class DbSeeder
{
    private static readonly string[] Names =
    {
        "Maverick", "NovaStrike", "ByteReaper", "GhostPixel", "IronClad", "VortexQueen",
        "ShadowFox", "BlazeRunner", "CrypticAce", "TitanFall", "NeonViper", "QuantumWolf",
        "RogueComet", "SteelHawk", "PhantomEdge", "DarkMatter", "FrostByte", "EmberKnight"
    };

    private static readonly string[] Regions = { "us-east", "us-west", "eu-west" };

    public static async Task SeedAsync(AppDbContext db, ILeaderboardCache leaderboard, ILogger logger)
    {
        if (await db.Players.AnyAsync())
        {
            await RehydrateLeaderboardAsync(db, leaderboard);
            return;
        }

        logger.LogInformation("Seeding demo players...");
        var rng = new Random(42);
        var password = BCrypt.Net.BCrypt.HashPassword("password123");

        foreach (var name in Names)
        {
            int elo = 900 + rng.Next(0, 900); // 900 - 1800
            int wins = rng.Next(0, 60);
            int losses = rng.Next(0, 60);

            var player = new Player
            {
                Username = name,
                Email = $"{name.ToLowerInvariant()}@demo.gg",
                PasswordHash = password,
                Elo = elo,
                Region = Regions[rng.Next(Regions.Length)],
                Stats = new PlayerStats
                {
                    Wins = wins,
                    Losses = losses,
                    Kills = rng.Next(50, 800),
                    Deaths = rng.Next(50, 800),
                    PlaytimeMinutes = rng.Next(60, 6000)
                }
            };
            db.Players.Add(player);
        }

        await db.SaveChangesAsync();
        await RehydrateLeaderboardAsync(db, leaderboard);
        logger.LogInformation("Seeded {Count} demo players (login with any name / password123).", Names.Length);
    }

    private static async Task RehydrateLeaderboardAsync(AppDbContext db, ILeaderboardCache leaderboard)
    {
        var players = await db.Players.AsNoTracking()
            .Select(p => new { p.Id, p.Username, p.Elo })
            .ToListAsync();
        foreach (var p in players)
            await leaderboard.UpsertAsync(p.Id, p.Username, p.Elo);
    }
}
