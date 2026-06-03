using GameLobby.Domain.Dtos;

namespace GameLobby.Infrastructure.Redis;

public interface IPartyService
{
    Task<PartyStateDto> CreateAsync(Guid leaderId, string username, int elo, string region, int maxSize);
    Task<PartyStateDto?> JoinAsync(string inviteCode, Guid playerId, string username, int elo);
    Task<PartyStateDto?> LeaveAsync(Guid playerId);
    Task<PartyStateDto?> GetByPlayerAsync(Guid playerId);
    Task<PartyStateDto?> GetAsync(Guid partyId);
}
