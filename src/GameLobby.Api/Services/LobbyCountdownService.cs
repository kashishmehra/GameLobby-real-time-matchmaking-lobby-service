using System.Collections.Concurrent;
using GameLobby.Api.Configuration;
using GameLobby.Api.Hubs;
using GameLobby.Domain.Dtos;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace GameLobby.Api.Services;

/// <summary>
/// Manages per-lobby auto-start countdowns. When every player is ready a timer starts; if it
/// elapses while everyone is still ready, the lobby's game session is created automatically.
/// </summary>
public class LobbyCountdownService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHubContext<LobbyHub> _hub;
    private readonly MatchmakingOptions _opt;
    private readonly ILogger<LobbyCountdownService> _log;
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _timers = new();

    public LobbyCountdownService(
        IServiceScopeFactory scopeFactory,
        IHubContext<LobbyHub> hub,
        IOptions<MatchmakingOptions> opt,
        ILogger<LobbyCountdownService> log)
    {
        _scopeFactory = scopeFactory;
        _hub = hub;
        _opt = opt.Value;
        _log = log;
    }

    private static string Group(Guid lobbyId) => $"lobby:{lobbyId}";

    public void Start(Guid lobbyId)
    {
        if (_timers.ContainsKey(lobbyId)) return;
        var cts = new CancellationTokenSource();
        if (!_timers.TryAdd(lobbyId, cts)) { cts.Dispose(); return; }

        int seconds = _opt.LobbyCountdownSeconds;
        _ = RunAsync(lobbyId, seconds, cts.Token);
        _ = _hub.Clients.Group(Group(lobbyId)).SendAsync("CountdownStarted", new CountdownDto(lobbyId, seconds));
    }

    public void Cancel(Guid lobbyId)
    {
        if (_timers.TryRemove(lobbyId, out var cts))
        {
            cts.Cancel();
            cts.Dispose();
            _ = _hub.Clients.Group(Group(lobbyId)).SendAsync("CountdownCancelled", lobbyId);
        }
    }

    private async Task RunAsync(Guid lobbyId, int seconds, CancellationToken ct)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(seconds), ct);

            using var scope = _scopeFactory.CreateScope();
            var lobbies = scope.ServiceProvider.GetRequiredService<LobbyService>();
            var sessions = scope.ServiceProvider.GetRequiredService<SessionService>();

            if (!await lobbies.AllReadyAsync(lobbyId)) return;

            var session = await sessions.CreateForLobbyAsync(lobbyId);
            if (session is not null)
            {
                _log.LogInformation("Lobby {Lobby} auto-started session {Session}.", lobbyId, session.SessionId);
                await _hub.Clients.Group(Group(lobbyId)).SendAsync("GameStarting", session);
            }
        }
        catch (OperationCanceledException) { /* a player unreadied */ }
        catch (Exception ex)
        {
            _log.LogError(ex, "Lobby countdown failed for {Lobby}.", lobbyId);
        }
        finally
        {
            _timers.TryRemove(lobbyId, out var cts);
            cts?.Dispose();
        }
    }
}
