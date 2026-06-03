using GameLobby.Domain.Enums;

namespace GameLobby.Domain.Entities;

public class Lobby
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Mode { get; set; } = "ranked";
    public string Region { get; set; } = "us-east";
    public LobbyStatus Status { get; set; } = LobbyStatus.Forming;
    public int MaxPlayers { get; set; } = 4;

    /// <summary>Average Elo of players at match time (for diagnostics).</summary>
    public int AverageElo { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<LobbyPlayer> Players { get; set; } = new();
    public GameSession? Session { get; set; }
}
