using GameLobby.Domain.Dtos;
using GameLobby.Domain.Entities;

namespace GameLobby.Api.Services;

public static class Mapping
{
    public static PlayerProfileDto ToProfile(Player p)
    {
        var s = p.Stats ?? new PlayerStats();
        return new PlayerProfileDto(
            p.Id, p.Username, p.Elo, p.Region, p.AvatarUrl,
            s.Wins, s.Losses, s.Kills, s.Deaths, s.PlaytimeMinutes,
            s.GamesPlayed, s.WinRate, s.KillDeathRatio);
    }

    public static PlayerStatsDto ToStats(PlayerStats s)
        => new(s.Wins, s.Losses, s.Kills, s.Deaths, s.PlaytimeMinutes,
            s.GamesPlayed, s.WinRate, s.KillDeathRatio);

    public static LobbyMemberDto ToMember(LobbyPlayer lp)
        => new(lp.PlayerId, lp.Username, lp.Elo, lp.IsReady, lp.IsHost);

    public static LobbyStateDto ToState(Lobby l)
        => new(
            l.Id, l.Mode, l.Region, l.Status, l.MaxPlayers, l.AverageElo,
            l.Players.OrderByDescending(p => p.Elo).Select(ToMember).ToList());

    public static GameSessionDto ToSession(GameSession s)
        => new(s.Id, s.LobbyId, s.JoinCode, s.Status, s.StartedAt);
}
