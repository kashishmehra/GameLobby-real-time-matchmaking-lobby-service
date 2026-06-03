using System.Text.Json;
using GameLobby.Domain.Dtos;
using StackExchange.Redis;

namespace GameLobby.Infrastructure.Redis;

public class RedisMatchmakingQueue : IMatchmakingQueue
{
    private readonly IDatabase _db;

    public RedisMatchmakingQueue(IConnectionMultiplexer mux) => _db = mux.GetDatabase();

    public async Task EnqueueAsync(QueueTicket ticket)
    {
        var poolKey = RedisKeys.Pool(ticket.Mode, ticket.Region);
        var json = JsonSerializer.Serialize(ticket);

        var tran = _db.CreateTransaction();
        _ = tran.SortedSetAddAsync(poolKey, ticket.PlayerId.ToString(), ticket.Elo);
        _ = tran.HashSetAsync(RedisKeys.Tickets, ticket.PlayerId.ToString(), json);
        _ = tran.SetAddAsync(RedisKeys.PoolIndex, $"{ticket.Mode}|{ticket.Region}");
        await tran.ExecuteAsync();
    }

    public async Task<bool> CancelAsync(Guid playerId)
    {
        var ticket = await GetTicketAsync(playerId);
        if (ticket is null) return false;

        var poolKey = RedisKeys.Pool(ticket.Mode, ticket.Region);
        var tran = _db.CreateTransaction();
        _ = tran.SortedSetRemoveAsync(poolKey, playerId.ToString());
        _ = tran.HashDeleteAsync(RedisKeys.Tickets, playerId.ToString());
        await tran.ExecuteAsync();
        return true;
    }

    public async Task<bool> IsQueuedAsync(Guid playerId)
        => await _db.HashExistsAsync(RedisKeys.Tickets, playerId.ToString());

    public async Task<IReadOnlyList<(string Mode, string Region)>> GetActivePoolsAsync()
    {
        var members = await _db.SetMembersAsync(RedisKeys.PoolIndex);
        var result = new List<(string, string)>();
        foreach (var m in members)
        {
            var parts = ((string)m!).Split('|');
            if (parts.Length == 2) result.Add((parts[0], parts[1]));
        }
        return result;
    }

    public async Task<IReadOnlyList<QueueTicket>> GetPoolAsync(string mode, string region)
    {
        var poolKey = RedisKeys.Pool(mode, region);
        // Ascending by Elo.
        var ids = await _db.SortedSetRangeByRankAsync(poolKey, 0, -1, Order.Ascending);
        if (ids.Length == 0) return Array.Empty<QueueTicket>();

        var fields = ids.Select(i => (RedisValue)(string)i!).ToArray();
        var jsons = await _db.HashGetAsync(RedisKeys.Tickets, fields);

        var tickets = new List<QueueTicket>();
        foreach (var j in jsons)
        {
            if (j.IsNullOrEmpty) continue;
            var t = JsonSerializer.Deserialize<QueueTicket>((string)j!);
            if (t is not null) tickets.Add(t);
        }
        return tickets;
    }

    public async Task<int> RemoveManyAsync(string mode, string region, IEnumerable<Guid> playerIds)
    {
        var poolKey = RedisKeys.Pool(mode, region);
        var ids = playerIds.ToArray();
        if (ids.Length == 0) return 0;

        var tran = _db.CreateTransaction();
        var removeTasks = new List<Task<bool>>();
        foreach (var id in ids)
        {
            // Only count a player as "claimed" if they were still present in the pool.
            removeTasks.Add(tran.SortedSetRemoveAsync(poolKey, id.ToString()));
            _ = tran.HashDeleteAsync(RedisKeys.Tickets, id.ToString());
        }
        await tran.ExecuteAsync();

        int removed = 0;
        foreach (var t in removeTasks)
            if (await t) removed++;
        return removed;
    }

    public async Task<QueueStatusDto> GetStatusAsync(Guid playerId)
    {
        var ticket = await GetTicketAsync(playerId);
        if (ticket is null) return new QueueStatusDto(false, -1, 0, 0);

        var poolKey = RedisKeys.Pool(ticket.Mode, ticket.Region);
        var rank = await _db.SortedSetRankAsync(poolKey, playerId.ToString(), Order.Ascending);
        var count = await _db.SortedSetLengthAsync(poolKey);
        var waitSeconds = (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - ticket.EnqueuedAtUnixMs) / 1000.0;

        return new QueueStatusDto(true, (int)(rank ?? 0), (int)count, Math.Round(waitSeconds, 1));
    }

    private async Task<QueueTicket?> GetTicketAsync(Guid playerId)
    {
        var json = await _db.HashGetAsync(RedisKeys.Tickets, playerId.ToString());
        return json.IsNullOrEmpty ? null : JsonSerializer.Deserialize<QueueTicket>((string)json!);
    }
}
