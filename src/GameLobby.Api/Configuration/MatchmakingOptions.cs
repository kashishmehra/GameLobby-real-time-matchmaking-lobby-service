namespace GameLobby.Api.Configuration;

public class MatchmakingOptions
{
    public const string Section = "Matchmaking";

    public int PlayersPerMatch { get; set; } = 4;
    public int TickIntervalMs { get; set; } = 1500;

    /// <summary>Initial allowed Elo spread within a freshly-formed group.</summary>
    public int BaseEloRange { get; set; } = 50;

    /// <summary>How much the allowed Elo spread grows for every second a player waits.</summary>
    public int EloRangeGrowthPerSecond { get; set; } = 20;

    public int MaxEloRange { get; set; } = 400;

    /// <summary>Seconds before a still-queued player is timed out and notified.</summary>
    public int QueueTimeoutSeconds { get; set; } = 120;

    /// <summary>Seconds a lobby waits (all-ready) before auto-starting.</summary>
    public int LobbyCountdownSeconds { get; set; } = 30;

    /// <summary>Optional URL that receives a POST whenever a match is formed.</summary>
    public string? MatchWebhookUrl { get; set; }

    public bool SeedDemoPlayers { get; set; } = true;
}
