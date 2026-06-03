namespace GameLobby.Infrastructure.Redis;

public static class RedisKeys
{
    // Sorted set per (mode, region): member = playerId, score = Elo.
    public static string Pool(string mode, string region) => $"mm:pool:{mode}:{region}";

    // Hash of all active tickets: field = playerId, value = JSON ticket.
    public const string Tickets = "mm:tickets";

    // Set tracking which (mode|region) pools currently exist, so the worker can iterate them.
    public const string PoolIndex = "mm:pools";

    // Global Elo leaderboard sorted set: member = playerId, score = Elo.
    public const string Leaderboard = "lb:elo";

    // Hash mapping playerId -> username for fast leaderboard rendering.
    public const string LeaderboardNames = "lb:names";

    // Weekly leaderboard sorted set (Elo points gained this ISO week); key rolls over automatically.
    public static string WeeklyLeaderboard(int isoYear, int isoWeek)
        => $"lb:weekly:{isoYear}-W{isoWeek:00}";

    // Party storage.
    public static string Party(Guid partyId) => $"party:{partyId}";
    public static string PartyMember(Guid playerId) => $"party:member:{playerId}";
}
