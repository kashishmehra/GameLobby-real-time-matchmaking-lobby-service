namespace GameLobby.Domain.Entities;

public class Player
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>Matchmaking rating. New players start at 1200.</summary>
    public int Elo { get; set; } = 1200;

    public string Region { get; set; } = "us-east";
    public string? AvatarUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public PlayerStats Stats { get; set; } = new();
}
