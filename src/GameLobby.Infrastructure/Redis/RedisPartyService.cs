using System.Text.Json;
using GameLobby.Domain.Dtos;
using StackExchange.Redis;

namespace GameLobby.Infrastructure.Redis;

public class RedisPartyService : IPartyService
{
    private readonly IDatabase _db;
    private static readonly TimeSpan Ttl = TimeSpan.FromHours(6);

    public RedisPartyService(IConnectionMultiplexer mux) => _db = mux.GetDatabase();

    private sealed class PartyMember
    {
        public Guid PlayerId { get; set; }
        public string Username { get; set; } = "";
        public int Elo { get; set; }
    }

    private sealed class Party
    {
        public Guid Id { get; set; }
        public string InviteCode { get; set; } = "";
        public Guid LeaderId { get; set; }
        public string Region { get; set; } = "us-east";
        public int MaxSize { get; set; }
        public List<PartyMember> Members { get; set; } = new();
    }

    private static string CodeKey(string code) => $"party:code:{code.ToUpperInvariant()}";

    public async Task<PartyStateDto> CreateAsync(Guid leaderId, string username, int elo, string region, int maxSize)
    {
        // If already in a party, leave it first.
        await LeaveAsync(leaderId);

        var party = new Party
        {
            Id = Guid.NewGuid(),
            InviteCode = GenerateCode(),
            LeaderId = leaderId,
            Region = region,
            MaxSize = Math.Max(2, maxSize),
            Members = { new PartyMember { PlayerId = leaderId, Username = username, Elo = elo } }
        };

        await PersistAsync(party);
        await _db.StringSetAsync(CodeKey(party.InviteCode), party.Id.ToString(), Ttl);
        await _db.StringSetAsync(RedisKeys.PartyMember(leaderId), party.Id.ToString(), Ttl);
        return ToDto(party);
    }

    public async Task<PartyStateDto?> JoinAsync(string inviteCode, Guid playerId, string username, int elo)
    {
        var partyIdVal = await _db.StringGetAsync(CodeKey(inviteCode));
        if (partyIdVal.IsNullOrEmpty) return null;

        var party = await LoadAsync(Guid.Parse((string)partyIdVal!));
        if (party is null) return null;
        if (party.Members.Count >= party.MaxSize) return ToDto(party);

        if (party.Members.All(m => m.PlayerId != playerId))
        {
            await LeaveAsync(playerId);
            party.Members.Add(new PartyMember { PlayerId = playerId, Username = username, Elo = elo });
            await PersistAsync(party);
            await _db.StringSetAsync(RedisKeys.PartyMember(playerId), party.Id.ToString(), Ttl);
        }
        return ToDto(party);
    }

    public async Task<PartyStateDto?> LeaveAsync(Guid playerId)
    {
        var mapped = await _db.StringGetAsync(RedisKeys.PartyMember(playerId));
        if (mapped.IsNullOrEmpty) return null;

        var party = await LoadAsync(Guid.Parse((string)mapped!));
        await _db.KeyDeleteAsync(RedisKeys.PartyMember(playerId));
        if (party is null) return null;

        party.Members.RemoveAll(m => m.PlayerId == playerId);

        if (party.Members.Count == 0)
        {
            await _db.KeyDeleteAsync(RedisKeys.Party(party.Id));
            await _db.KeyDeleteAsync(CodeKey(party.InviteCode));
            return null;
        }

        if (party.LeaderId == playerId)
            party.LeaderId = party.Members[0].PlayerId; // promote next member

        await PersistAsync(party);
        return ToDto(party);
    }

    public async Task<PartyStateDto?> GetByPlayerAsync(Guid playerId)
    {
        var mapped = await _db.StringGetAsync(RedisKeys.PartyMember(playerId));
        if (mapped.IsNullOrEmpty) return null;
        var party = await LoadAsync(Guid.Parse((string)mapped!));
        return party is null ? null : ToDto(party);
    }

    public async Task<PartyStateDto?> GetAsync(Guid partyId)
    {
        var party = await LoadAsync(partyId);
        return party is null ? null : ToDto(party);
    }

    private async Task<Party?> LoadAsync(Guid partyId)
    {
        var json = await _db.StringGetAsync(RedisKeys.Party(partyId));
        return json.IsNullOrEmpty ? null : JsonSerializer.Deserialize<Party>((string)json!);
    }

    private async Task PersistAsync(Party party)
    {
        await _db.StringSetAsync(RedisKeys.Party(party.Id), JsonSerializer.Serialize(party), Ttl);
        foreach (var m in party.Members)
            await _db.KeyExpireAsync(RedisKeys.PartyMember(m.PlayerId), Ttl);
        await _db.KeyExpireAsync(CodeKey(party.InviteCode), Ttl);
    }

    private static PartyStateDto ToDto(Party p) => new(
        p.Id, p.InviteCode, p.LeaderId, p.Region, p.MaxSize,
        p.Members.Select(m => new PartyMemberDto(m.PlayerId, m.Username, m.Elo, m.PlayerId == p.LeaderId)).ToList());

    private static string GenerateCode()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        return string.Concat(Enumerable.Range(0, 6).Select(_ => alphabet[Random.Shared.Next(alphabet.Length)]));
    }
}
