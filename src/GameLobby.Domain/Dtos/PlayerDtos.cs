namespace GameLobby.Domain.Dtos;

public record PlayerProfileDto(
    Guid Id,
    string Username,
    int Elo,
    string Region,
    string? AvatarUrl,
    int Wins,
    int Losses,
    int Kills,
    int Deaths,
    int PlaytimeMinutes,
    int GamesPlayed,
    double WinRate,
    double KillDeathRatio);

public record PlayerStatsDto(
    int Wins,
    int Losses,
    int Kills,
    int Deaths,
    int PlaytimeMinutes,
    int GamesPlayed,
    double WinRate,
    double KillDeathRatio);

public record UpdatePlayerRequest(string? DisplayName, string? AvatarUrl);

public record LeaderboardEntryDto(int Rank, Guid PlayerId, string Username, int Elo);

public record MatchHistoryItemDto(
    Guid SessionId,
    string Mode,
    DateTime PlayedAt,
    bool Won,
    int Kills,
    int Deaths,
    int EloBefore,
    int EloAfter);
