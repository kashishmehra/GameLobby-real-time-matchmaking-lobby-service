using System.Collections.Concurrent;
using GameLobby.Domain.Dtos;
using GameLobby.Infrastructure.Redis;

namespace GameLobby.Tests.Integration;

/// <summary>In-memory leaderboard so integration tests don't need a real Redis.</summary>
public class InMemoryLeaderboardCache : ILeaderboardCache
{
    private readonly ConcurrentDictionary<Guid, (string Name, int Elo)> _global = new();
    private readonly ConcurrentDictionary<Guid, (string Name, double Points)> _weekly = new();

    public Task UpsertAsync(Guid playerId, string username, int elo)
    {
        _global[playerId] = (username, elo);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<LeaderboardEntryDto>> GetTopAsync(int count = 100)
    {
        var list = _global
            .OrderByDescending(kv => kv.Value.Elo)
            .Take(count)
            .Select((kv, i) => new LeaderboardEntryDto(i + 1, kv.Key, kv.Value.Name, kv.Value.Elo))
            .ToList();
        return Task.FromResult<IReadOnlyList<LeaderboardEntryDto>>(list);
    }

    public Task<LeaderboardEntryDto?> GetPlayerAsync(Guid playerId)
    {
        if (!_global.TryGetValue(playerId, out var v)) return Task.FromResult<LeaderboardEntryDto?>(null);
        int rank = _global.Values.Count(x => x.Elo > v.Elo) + 1;
        return Task.FromResult<LeaderboardEntryDto?>(new LeaderboardEntryDto(rank, playerId, v.Name, v.Elo));
    }

    public Task AddWeeklyPointsAsync(Guid playerId, string username, int deltaElo)
    {
        _weekly.AddOrUpdate(playerId, (username, deltaElo),
            (_, cur) => (username, cur.Points + deltaElo));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<LeaderboardEntryDto>> GetWeeklyTopAsync(int count = 100)
    {
        var list = _weekly
            .OrderByDescending(kv => kv.Value.Points)
            .Take(count)
            .Select((kv, i) => new LeaderboardEntryDto(i + 1, kv.Key, kv.Value.Name, (int)kv.Value.Points))
            .ToList();
        return Task.FromResult<IReadOnlyList<LeaderboardEntryDto>>(list);
    }
}

/// <summary>In-memory matchmaking queue for integration tests.</summary>
public class InMemoryMatchmakingQueue : IMatchmakingQueue
{
    private readonly ConcurrentDictionary<Guid, QueueTicket> _tickets = new();

    public Task EnqueueAsync(QueueTicket ticket)
    {
        _tickets[ticket.PlayerId] = ticket;
        return Task.CompletedTask;
    }

    public Task<bool> CancelAsync(Guid playerId) => Task.FromResult(_tickets.TryRemove(playerId, out _));

    public Task<bool> IsQueuedAsync(Guid playerId) => Task.FromResult(_tickets.ContainsKey(playerId));

    public Task<IReadOnlyList<(string Mode, string Region)>> GetActivePoolsAsync()
    {
        var pools = _tickets.Values.Select(t => (t.Mode, t.Region)).Distinct().ToList();
        return Task.FromResult<IReadOnlyList<(string, string)>>(pools);
    }

    public Task<IReadOnlyList<QueueTicket>> GetPoolAsync(string mode, string region)
    {
        var list = _tickets.Values
            .Where(t => t.Mode == mode && t.Region == region)
            .OrderBy(t => t.Elo)
            .ToList();
        return Task.FromResult<IReadOnlyList<QueueTicket>>(list);
    }

    public Task<int> RemoveManyAsync(string mode, string region, IEnumerable<Guid> playerIds)
    {
        int removed = playerIds.Count(id => _tickets.TryRemove(id, out _));
        return Task.FromResult(removed);
    }

    public Task<QueueStatusDto> GetStatusAsync(Guid playerId)
    {
        if (!_tickets.TryGetValue(playerId, out var t))
            return Task.FromResult(new QueueStatusDto(false, -1, 0, 0));
        var pool = _tickets.Values.Where(x => x.Mode == t.Mode && x.Region == t.Region)
            .OrderBy(x => x.Elo).ToList();
        int pos = pool.FindIndex(x => x.PlayerId == playerId);
        return Task.FromResult(new QueueStatusDto(true, pos, pool.Count, 0));
    }
}

/// <summary>Minimal in-memory party service for integration tests.</summary>
public class InMemoryPartyService : IPartyService
{
    private record Member(Guid Id, string Name, int Elo);
    private class Party
    {
        public Guid Id = Guid.NewGuid();
        public string Code = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        public Guid Leader;
        public string Region = "us-east";
        public int MaxSize;
        public List<Member> Members = new();
    }

    private readonly ConcurrentDictionary<Guid, Party> _parties = new();
    private readonly ConcurrentDictionary<Guid, Guid> _memberToParty = new();

    public Task<PartyStateDto> CreateAsync(Guid leaderId, string username, int elo, string region, int maxSize)
    {
        var p = new Party { Leader = leaderId, Region = region, MaxSize = maxSize };
        p.Members.Add(new Member(leaderId, username, elo));
        _parties[p.Id] = p;
        _memberToParty[leaderId] = p.Id;
        return Task.FromResult(ToDto(p));
    }

    public Task<PartyStateDto?> JoinAsync(string inviteCode, Guid playerId, string username, int elo)
    {
        var p = _parties.Values.FirstOrDefault(x => x.Code == inviteCode.ToUpperInvariant());
        if (p is null) return Task.FromResult<PartyStateDto?>(null);
        if (p.Members.All(m => m.Id != playerId)) p.Members.Add(new Member(playerId, username, elo));
        _memberToParty[playerId] = p.Id;
        return Task.FromResult<PartyStateDto?>(ToDto(p));
    }

    public Task<PartyStateDto?> LeaveAsync(Guid playerId)
    {
        if (!_memberToParty.TryRemove(playerId, out var pid)) return Task.FromResult<PartyStateDto?>(null);
        if (!_parties.TryGetValue(pid, out var p)) return Task.FromResult<PartyStateDto?>(null);
        p.Members.RemoveAll(m => m.Id == playerId);
        if (p.Members.Count == 0) { _parties.TryRemove(pid, out _); return Task.FromResult<PartyStateDto?>(null); }
        if (p.Leader == playerId) p.Leader = p.Members[0].Id;
        return Task.FromResult<PartyStateDto?>(ToDto(p));
    }

    public Task<PartyStateDto?> GetByPlayerAsync(Guid playerId)
    {
        if (_memberToParty.TryGetValue(playerId, out var pid) && _parties.TryGetValue(pid, out var p))
            return Task.FromResult<PartyStateDto?>(ToDto(p));
        return Task.FromResult<PartyStateDto?>(null);
    }

    public Task<PartyStateDto?> GetAsync(Guid partyId)
        => Task.FromResult(_parties.TryGetValue(partyId, out var p) ? ToDto(p) : null);

    private static PartyStateDto ToDto(Party p) => new(
        p.Id, p.Code, p.Leader, p.Region, p.MaxSize,
        p.Members.Select(m => new PartyMemberDto(m.Id, m.Name, m.Elo, m.Id == p.Leader)).ToList());
}
