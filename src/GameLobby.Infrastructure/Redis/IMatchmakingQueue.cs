using GameLobby.Domain.Dtos;

namespace GameLobby.Infrastructure.Redis;

public interface IMatchmakingQueue
{
    Task EnqueueAsync(QueueTicket ticket);
    Task<bool> CancelAsync(Guid playerId);
    Task<bool> IsQueuedAsync(Guid playerId);

    /// <summary>All distinct (mode, region) pools currently holding tickets.</summary>
    Task<IReadOnlyList<(string Mode, string Region)>> GetActivePoolsAsync();

    /// <summary>Tickets in a pool ordered by Elo ascending.</summary>
    Task<IReadOnlyList<QueueTicket>> GetPoolAsync(string mode, string region);

    /// <summary>Atomically removes a set of players from a pool. Returns players actually removed.</summary>
    Task<int> RemoveManyAsync(string mode, string region, IEnumerable<Guid> playerIds);

    Task<QueueStatusDto> GetStatusAsync(Guid playerId);
}
