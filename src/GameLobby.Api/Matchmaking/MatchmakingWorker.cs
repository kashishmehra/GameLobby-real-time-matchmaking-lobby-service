using GameLobby.Api.Configuration;
using GameLobby.Api.Hubs;
using GameLobby.Api.Services;
using GameLobby.Domain.Dtos;
using GameLobby.Domain.Services;
using GameLobby.Infrastructure.Redis;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace GameLobby.Api.Matchmaking;

/// <summary>
/// Background service that polls the Redis queue, groups players of similar Elo (search window
/// widens with wait time, parties stay together), creates lobbies, notifies matched players,
/// and times out players who have waited too long.
/// </summary>
public class MatchmakingWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IMatchmakingQueue _queue;
    private readonly IHubContext<MatchmakingHub> _hub;
    private readonly WebhookNotifier _webhook;
    private readonly MatchmakingOptions _opt;
    private readonly ILogger<MatchmakingWorker> _log;

    public MatchmakingWorker(
        IServiceScopeFactory scopeFactory,
        IMatchmakingQueue queue,
        IHubContext<MatchmakingHub> hub,
        WebhookNotifier webhook,
        IOptions<MatchmakingOptions> opt,
        ILogger<MatchmakingWorker> log)
    {
        _scopeFactory = scopeFactory;
        _queue = queue;
        _hub = hub;
        _webhook = webhook;
        _opt = opt.Value;
        _log = log;
    }

    private MatchmakingParameters Params => new(
        _opt.PlayersPerMatch, _opt.BaseEloRange, _opt.EloRangeGrowthPerSecond, _opt.MaxEloRange);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _log.LogInformation("Matchmaking worker started ({Players}/match, tick {Tick}ms).",
            _opt.PlayersPerMatch, _opt.TickIntervalMs);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await TickAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Matchmaking tick failed.");
            }

            try { await Task.Delay(_opt.TickIntervalMs, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _log.LogInformation("Matchmaking worker stopping gracefully; in-flight lobbies are already persisted.");
        await base.StopAsync(cancellationToken);
    }

    private async Task TickAsync(CancellationToken ct)
    {
        var pools = await _queue.GetActivePoolsAsync();
        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        int totalQueued = 0;

        foreach (var (mode, region) in pools)
        {
            if (ct.IsCancellationRequested) return;

            var tickets = await _queue.GetPoolAsync(mode, region);
            totalQueued += tickets.Count;

            await TimeoutStaleTicketsAsync(mode, region, tickets, nowMs);

            if (tickets.Count < _opt.PlayersPerMatch) continue;

            var groups = MatchGrouping.FormGroups(tickets, Params, nowMs);
            foreach (var group in groups)
                await TryCreateMatchAsync(mode, region, group, nowMs);
        }

        MatchmakingMetrics.QueueSize.Set(totalQueued);
    }

    private async Task TimeoutStaleTicketsAsync(
        string mode, string region, IReadOnlyList<QueueTicket> tickets, long nowMs)
    {
        if (_opt.QueueTimeoutSeconds <= 0) return;

        foreach (var t in tickets)
        {
            double waited = (nowMs - t.EnqueuedAtUnixMs) / 1000.0;
            if (waited < _opt.QueueTimeoutSeconds) continue;

            await _queue.RemoveManyAsync(mode, region, new[] { t.PlayerId });
            MatchmakingMetrics.QueueTimeouts.Inc();
            await _hub.Clients.User(t.PlayerId.ToString())
                .SendAsync("MatchmakingTimeout", new MatchmakingTimeoutDto(mode, region, Math.Round(waited, 1)));
            _log.LogInformation("Player {Player} timed out of {Mode}/{Region} after {Wait}s.",
                t.Username, mode, region, Math.Round(waited, 1));
        }
    }

    private async Task TryCreateMatchAsync(
        string mode, string region, IReadOnlyList<QueueTicket> group, long nowMs)
    {
        var removed = await _queue.RemoveManyAsync(mode, region, group.Select(t => t.PlayerId));
        if (removed != group.Count)
        {
            foreach (var t in group)
                await _queue.EnqueueAsync(t);
            return;
        }

        using var scope = _scopeFactory.CreateScope();
        var matchmaking = scope.ServiceProvider.GetRequiredService<MatchmakingService>();
        var state = await matchmaking.CreateLobbyAsync(mode, region, group);

        var payload = new MatchFoundDto(state.LobbyId, state.Mode, state.Region, state.AverageElo, state.Players);

        foreach (var member in state.Players)
            await _hub.Clients.User(member.PlayerId.ToString()).SendAsync("MatchFound", payload);

        // Metrics + webhook.
        MatchmakingMetrics.MatchesFormed.Inc();
        MatchmakingMetrics.PlayersMatched.Inc(group.Count);
        foreach (var t in group)
            MatchmakingMetrics.MatchWaitSeconds.Observe((nowMs - t.EnqueuedAtUnixMs) / 1000.0);
        await _webhook.NotifyMatchFoundAsync(payload);

        _log.LogInformation("Match found: lobby {Lobby} ({Count} players, avg Elo {Elo}).",
            state.LobbyId, state.Players.Count, state.AverageElo);
    }
}
