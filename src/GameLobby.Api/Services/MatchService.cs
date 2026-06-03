using GameLobby.Domain.Dtos;
using GameLobby.Domain.Entities;
using GameLobby.Domain.Enums;
using GameLobby.Domain.Services;
using GameLobby.Infrastructure.Data;
using GameLobby.Infrastructure.Redis;
using Microsoft.EntityFrameworkCore;

namespace GameLobby.Api.Services;

public class MatchService
{
    private readonly AppDbContext _db;
    private readonly ILeaderboardCache _leaderboard;
    private readonly ILogger<MatchService> _log;

    public MatchService(AppDbContext db, ILeaderboardCache leaderboard, ILogger<MatchService> log)
    {
        _db = db;
        _leaderboard = leaderboard;
        _log = log;
    }

    /// <summary>
    /// Applies a finished match: updates K/D, wins/losses, playtime, recomputes Elo for every
    /// participant against the average rating of their opponents, and refreshes the leaderboard.
    /// </summary>
    public async Task<IReadOnlyList<PlayerProfileDto>> SubmitAsync(SubmitMatchResultRequest req)
    {
        var session = await _db.GameSessions
            .Include(s => s.Results)
            .FirstOrDefaultAsync(s => s.Id == req.SessionId)
            ?? throw new InvalidOperationException("Session not found.");

        if (session.Status == SessionStatus.Completed)
            throw new InvalidOperationException("Session already finalized.");

        var playerIds = req.Results.Select(r => r.PlayerId).Distinct().ToList();
        var players = await _db.Players
            .Include(p => p.Stats)
            .Where(p => playerIds.Contains(p.Id))
            .ToListAsync();

        if (players.Count != playerIds.Count)
            throw new InvalidOperationException("One or more players in the result do not exist.");

        // Snapshot pre-match Elo so opponent averages are computed consistently.
        var eloBefore = players.ToDictionary(p => p.Id, p => p.Elo);
        int playtimeMinutes = ComputePlaytimeMinutes(session);

        var updated = new List<PlayerProfileDto>();

        foreach (var result in req.Results)
        {
            var player = players.First(p => p.Id == result.PlayerId);
            player.Stats ??= new PlayerStats { PlayerId = player.Id };

            int opponentAvg = OpponentAverage(eloBefore, result.PlayerId);
            int before = eloBefore[result.PlayerId];
            int after = EloCalculator.Apply(before, opponentAvg, result.Won);

            player.Elo = after;
            player.Stats.Kills += result.Kills;
            player.Stats.Deaths += result.Deaths;
            player.Stats.PlaytimeMinutes += playtimeMinutes;
            if (result.Won) player.Stats.Wins++; else player.Stats.Losses++;

            _db.MatchResults.Add(new MatchResult
            {
                SessionId = session.Id,
                PlayerId = player.Id,
                Kills = result.Kills,
                Deaths = result.Deaths,
                Won = result.Won,
                EloBefore = before,
                EloAfter = after
            });

            updated.Add(Mapping.ToProfile(player));
        }

        session.Status = SessionStatus.Completed;
        session.EndedAt = DateTime.UtcNow;

        var lobby = await _db.Lobbies.FindAsync(session.LobbyId);
        if (lobby is not null) lobby.Status = LobbyStatus.Completed;

        await _db.SaveChangesAsync();

        // Keep the Redis leaderboards in sync with the new ratings.
        foreach (var p in players)
        {
            await _leaderboard.UpsertAsync(p.Id, p.Username, p.Elo);
            int delta = p.Elo - eloBefore[p.Id];
            if (delta != 0) await _leaderboard.AddWeeklyPointsAsync(p.Id, p.Username, delta);
        }

        _log.LogInformation("Finalized session {SessionId} for {Count} players.", session.Id, players.Count);
        return updated;
    }

    private static int OpponentAverage(IReadOnlyDictionary<Guid, int> elo, Guid playerId)
    {
        var opponents = elo.Where(kv => kv.Key != playerId).Select(kv => kv.Value).ToList();
        return opponents.Count == 0 ? elo[playerId] : (int)Math.Round(opponents.Average());
    }

    private static int ComputePlaytimeMinutes(GameSession session)
    {
        var end = session.EndedAt ?? DateTime.UtcNow;
        var minutes = (int)Math.Round((end - session.StartedAt).TotalMinutes);
        return Math.Clamp(minutes, 1, 240);
    }
}
