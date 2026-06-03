namespace GameLobby.Domain.Dtos;

/// <summary>An entry sitting in the Redis matchmaking queue.</summary>
public record QueueTicket(
    Guid PlayerId,
    string Username,
    int Elo,
    string Region,
    string Mode,
    long EnqueuedAtUnixMs,
    Guid? PartyId = null);

public record JoinQueueRequest(string Mode = "ranked");

public record QueueStatusDto(bool InQueue, int Position, int PlayersInQueue, double WaitSeconds);

public record MatchmakingTimeoutDto(string Mode, string Region, double WaitedSeconds);

public record MatchFoundDto(Guid LobbyId, string Mode, string Region, int AverageElo, IReadOnlyList<LobbyMemberDto> Players);
