using GameLobby.Domain.Dtos;

namespace GameLobby.Domain.Services;

public record MatchmakingParameters(
    int PlayersPerMatch,
    int BaseEloRange,
    int EloRangeGrowthPerSecond,
    int MaxEloRange);

/// <summary>
/// Pure matchmaking grouping logic (no I/O), so it can be unit-tested in isolation.
/// Groups players of similar Elo into matches of exactly <c>PlayersPerMatch</c>, keeping parties
/// intact, and widening the allowed Elo spread the longer players have waited (priority for waiters).
/// </summary>
public static class MatchGrouping
{
    private sealed class Unit
    {
        public required List<QueueTicket> Tickets { get; init; }
        public int Size => Tickets.Count;
        public double AvgElo => Tickets.Average(t => t.Elo);
        public long OldestEnqueue => Tickets.Min(t => t.EnqueuedAtUnixMs);
    }

    public static int AllowedRange(long enqueuedAtUnixMs, long nowMs, MatchmakingParameters p)
    {
        double waitSeconds = Math.Max(0, (nowMs - enqueuedAtUnixMs) / 1000.0);
        double range = p.BaseEloRange + p.EloRangeGrowthPerSecond * waitSeconds;
        return (int)Math.Clamp(range, p.BaseEloRange, p.MaxEloRange);
    }

    /// <summary>
    /// Forms as many full matches as possible from the supplied tickets.
    /// Returns each match as a flat list of tickets.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<QueueTicket>> FormGroups(
        IReadOnlyList<QueueTicket> tickets, MatchmakingParameters p, long nowMs)
    {
        // Build units: parties stay together, solos are size-1 units.
        var units = tickets
            .GroupBy(t => t.PartyId ?? Guid.NewGuid()) // null party -> unique key per solo
            .Select(g => new Unit { Tickets = g.ToList() })
            .Where(u => u.Size <= p.PlayersPerMatch) // oversized parties can't fit a match
            .OrderBy(u => u.AvgElo)
            .ToList();

        var matches = new List<IReadOnlyList<QueueTicket>>();

        bool progress = true;
        while (progress)
        {
            progress = false;
            for (int i = 0; i < units.Count; i++)
            {
                var chosen = new List<Unit>();
                int count = 0;

                // Greedily pack units (no splitting a party) starting at the anchor.
                for (int j = i; j < units.Count && count < p.PlayersPerMatch; j++)
                {
                    if (count + units[j].Size <= p.PlayersPerMatch)
                    {
                        chosen.Add(units[j]);
                        count += units[j].Size;
                    }
                }

                if (count != p.PlayersPerMatch) continue;

                var players = chosen.SelectMany(u => u.Tickets).ToList();
                int spread = players.Max(t => t.Elo) - players.Min(t => t.Elo);
                int allowed = players.Max(t => AllowedRange(t.EnqueuedAtUnixMs, nowMs, p));

                if (spread <= allowed)
                {
                    matches.Add(players);
                    foreach (var u in chosen) units.Remove(u);
                    progress = true;
                    break; // restart scan since the unit list changed
                }
            }
        }

        return matches;
    }
}
