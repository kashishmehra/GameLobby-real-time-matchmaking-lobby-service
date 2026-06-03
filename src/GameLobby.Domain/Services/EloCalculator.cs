namespace GameLobby.Domain.Services;

/// <summary>
/// Standard Elo rating system.
/// Expected score E = 1 / (1 + 10^((opponentElo - playerElo) / 400)).
/// New rating = old + K * (actual - expected), where actual is 1 for a win, 0 for a loss.
/// </summary>
public static class EloCalculator
{
    public const int DefaultK = 32;

    public static double ExpectedScore(int playerElo, int opponentElo)
        => 1.0 / (1.0 + Math.Pow(10, (opponentElo - playerElo) / 400.0));

    /// <summary>
    /// Computes the new Elo for a player given the average Elo of the opposing field.
    /// </summary>
    public static int Apply(int playerElo, int opponentAverageElo, bool won, int k = DefaultK)
    {
        double expected = ExpectedScore(playerElo, opponentAverageElo);
        double actual = won ? 1.0 : 0.0;
        int delta = (int)Math.Round(k * (actual - expected));
        return Math.Max(0, playerElo + delta);
    }

    /// <summary>Bucket key used to group similarly-rated players in the queue (200-wide bands).</summary>
    public static string BucketKey(int elo, int width = 200)
    {
        int low = (elo / width) * width;
        return $"{low}-{low + width}";
    }
}
