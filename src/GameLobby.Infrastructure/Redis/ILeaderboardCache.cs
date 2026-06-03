using GameLobby.Domain.Dtos;

namespace GameLobby.Infrastructure.Redis;

public interface ILeaderboardCache
{
    Task UpsertAsync(Guid playerId, string username, int elo);
    Task<IReadOnlyList<LeaderboardEntryDto>> GetTopAsync(int count = 100);
    Task<LeaderboardEntryDto?> GetPlayerAsync(Guid playerId);

    /// <summary>Adds Elo points earned this week to the auto-resetting weekly board.</summary>
    Task AddWeeklyPointsAsync(Guid playerId, string username, int deltaElo);
    Task<IReadOnlyList<LeaderboardEntryDto>> GetWeeklyTopAsync(int count = 100);
}
