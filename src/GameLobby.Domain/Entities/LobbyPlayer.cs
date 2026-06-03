namespace GameLobby.Domain.Entities;

public class LobbyPlayer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LobbyId { get; set; }
    public Guid PlayerId { get; set; }

    public string Username { get; set; } = string.Empty;
    public int Elo { get; set; }
    public bool IsReady { get; set; }
    public bool IsHost { get; set; }
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;

    public Lobby? Lobby { get; set; }
}
