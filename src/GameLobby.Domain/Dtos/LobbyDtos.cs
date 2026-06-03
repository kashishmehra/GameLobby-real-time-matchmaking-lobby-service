using GameLobby.Domain.Enums;

namespace GameLobby.Domain.Dtos;

public record LobbyMemberDto(Guid PlayerId, string Username, int Elo, bool IsReady, bool IsHost);

public record LobbyStateDto(
    Guid LobbyId,
    string Mode,
    string Region,
    LobbyStatus Status,
    int MaxPlayers,
    int AverageElo,
    IReadOnlyList<LobbyMemberDto> Players);

public record GameSessionDto(Guid SessionId, Guid LobbyId, string JoinCode, SessionStatus Status, DateTime StartedAt);

public record ChatMessageDto(string Sender, string Message, DateTime SentAt);

public record CountdownDto(Guid LobbyId, int Seconds);

public record PlayerMatchResultDto(Guid PlayerId, int Kills, int Deaths, bool Won);

public record SubmitMatchResultRequest(Guid SessionId, IReadOnlyList<PlayerMatchResultDto> Results);
