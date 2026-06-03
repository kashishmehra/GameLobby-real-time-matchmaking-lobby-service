namespace GameLobby.Domain.Dtos;

public record PartyMemberDto(Guid PlayerId, string Username, int Elo, bool IsLeader);

public record PartyStateDto(
    Guid PartyId,
    string InviteCode,
    Guid LeaderId,
    string Region,
    int MaxSize,
    IReadOnlyList<PartyMemberDto> Members);

public record JoinPartyRequest(string InviteCode);
