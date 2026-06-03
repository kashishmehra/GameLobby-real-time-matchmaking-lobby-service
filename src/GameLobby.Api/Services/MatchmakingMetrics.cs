using Prometheus;

namespace GameLobby.Api.Services;

/// <summary>Custom Prometheus metrics for the matchmaking subsystem, exposed at /metrics.</summary>
public static class MatchmakingMetrics
{
    public static readonly Gauge QueueSize = Metrics.CreateGauge(
        "gamelobby_queue_players", "Number of players currently waiting in matchmaking queues.");

    public static readonly Counter MatchesFormed = Metrics.CreateCounter(
        "gamelobby_matches_formed_total", "Total number of matches the worker has formed.");

    public static readonly Counter PlayersMatched = Metrics.CreateCounter(
        "gamelobby_players_matched_total", "Total number of players placed into matches.");

    public static readonly Counter QueueTimeouts = Metrics.CreateCounter(
        "gamelobby_queue_timeouts_total", "Total number of players removed from the queue on timeout.");

    public static readonly Histogram MatchWaitSeconds = Metrics.CreateHistogram(
        "gamelobby_match_wait_seconds", "Seconds a player waited before being matched.",
        new HistogramConfiguration { Buckets = Histogram.LinearBuckets(1, 5, 12) });
}
