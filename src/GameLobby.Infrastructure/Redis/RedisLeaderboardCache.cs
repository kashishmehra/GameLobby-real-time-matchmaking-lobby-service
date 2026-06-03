using System.Globalization;
using GameLobby.Domain.Dtos;
using StackExchange.Redis;

namespace GameLobby.Infrastructure.Redis;

public class RedisLeaderboardCache : ILeaderboardCache
{
    private readonly IDatabase _db;

    public RedisLeaderboardCache(IConnectionMultiplexer mux) => _db = mux.GetDatabase();

    private static string CurrentWeeklyKey()
    {
        var now = DateTime.UtcNow;
        int week = ISOWeek.GetWeekOfYear(now);
        int year = ISOWeek.GetYear(now);
        return RedisKeys.WeeklyLeaderboard(year, week);
    }

    public async Task AddWeeklyPointsAsync(Guid playerId, string username, int deltaElo)
    {
        var key = CurrentWeeklyKey();
        await _db.SortedSetIncrementAsync(key, playerId.ToString(), deltaElo);
        await _db.HashSetAsync(RedisKeys.LeaderboardNames, playerId.ToString(), username);
        // Keep weekly keys from accumulating forever.
        await _db.KeyExpireAsync(key, TimeSpan.FromDays(21));
    }

    public Task<IReadOnlyList<LeaderboardEntryDto>> GetWeeklyTopAsync(int count = 100)
        => GetTopFromKeyAsync(CurrentWeeklyKey(), count);

    public async Task UpsertAsync(Guid playerId, string username, int elo)
    {
        var tran = _db.CreateTransaction();
        _ = tran.SortedSetAddAsync(RedisKeys.Leaderboard, playerId.ToString(), elo);
        _ = tran.HashSetAsync(RedisKeys.LeaderboardNames, playerId.ToString(), username);
        await tran.ExecuteAsync();
    }

    public Task<IReadOnlyList<LeaderboardEntryDto>> GetTopAsync(int count = 100)
        => GetTopFromKeyAsync(RedisKeys.Leaderboard, count);

    private async Task<IReadOnlyList<LeaderboardEntryDto>> GetTopFromKeyAsync(string key, int count)
    {
        var entries = await _db.SortedSetRangeByRankWithScoresAsync(
            key, 0, count - 1, Order.Descending);

        if (entries.Length == 0) return Array.Empty<LeaderboardEntryDto>();

        var idFields = entries.Select(e => (RedisValue)(string)e.Element!).ToArray();
        var names = await _db.HashGetAsync(RedisKeys.LeaderboardNames, idFields);

        var result = new List<LeaderboardEntryDto>(entries.Length);
        for (int i = 0; i < entries.Length; i++)
        {
            var id = Guid.Parse((string)entries[i].Element!);
            var name = names[i].IsNullOrEmpty ? "unknown" : (string)names[i]!;
            result.Add(new LeaderboardEntryDto(i + 1, id, name, (int)entries[i].Score));
        }
        return result;
    }

    public async Task<LeaderboardEntryDto?> GetPlayerAsync(Guid playerId)
    {
        var member = (RedisValue)playerId.ToString();
        var score = await _db.SortedSetScoreAsync(RedisKeys.Leaderboard, member);
        if (score is null) return null;

        var rank = await _db.SortedSetRankAsync(RedisKeys.Leaderboard, member, Order.Descending);
        var name = await _db.HashGetAsync(RedisKeys.LeaderboardNames, member);

        return new LeaderboardEntryDto(
            (int)(rank ?? 0) + 1,
            playerId,
            name.IsNullOrEmpty ? "unknown" : (string)name!,
            (int)score.Value);
    }
}
