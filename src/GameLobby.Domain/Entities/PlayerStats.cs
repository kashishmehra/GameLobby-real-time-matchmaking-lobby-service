namespace GameLobby.Domain.Entities;

public class PlayerStats
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }

    public int Wins { get; set; }
    public int Losses { get; set; }
    public int Kills { get; set; }
    public int Deaths { get; set; }
    public int PlaytimeMinutes { get; set; }

    public int GamesPlayed => Wins + Losses;
    public double WinRate => GamesPlayed == 0 ? 0 : Math.Round((double)Wins / GamesPlayed, 3);
    public double KillDeathRatio => Deaths == 0 ? Kills : Math.Round((double)Kills / Deaths, 2);

    public Player? Player { get; set; }
}
