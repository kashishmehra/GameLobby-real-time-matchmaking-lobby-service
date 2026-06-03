namespace GameLobby.Domain.Entities;

public class MatchResult
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SessionId { get; set; }
    public Guid PlayerId { get; set; }

    public int Kills { get; set; }
    public int Deaths { get; set; }
    public bool Won { get; set; }

    /// <summary>Elo before the match (snapshot for auditing).</summary>
    public int EloBefore { get; set; }
    /// <summary>Elo after applying the result.</summary>
    public int EloAfter { get; set; }

    public GameSession? Session { get; set; }
}
