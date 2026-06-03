using GameLobby.Api.Services;
using GameLobby.Domain.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace GameLobby.Api.Hubs;

[Authorize]
public class LobbyHub : Hub
{
    private readonly LobbyService _lobbies;
    private readonly SessionService _sessions;
    private readonly LobbyCountdownService _countdown;
    private readonly ILogger<LobbyHub> _log;

    public LobbyHub(
        LobbyService lobbies,
        SessionService sessions,
        LobbyCountdownService countdown,
        ILogger<LobbyHub> log)
    {
        _lobbies = lobbies;
        _sessions = sessions;
        _countdown = countdown;
        _log = log;
    }

    private static string Group(Guid lobbyId) => $"lobby:{lobbyId}";

    public async Task<LobbyStateDto> JoinLobby(Guid lobbyId)
    {
        var playerId = Context.User!.GetPlayerId();
        if (!await _lobbies.IsMemberAsync(lobbyId, playerId))
            throw new HubException("You are not a member of this lobby.");

        await Groups.AddToGroupAsync(Context.ConnectionId, Group(lobbyId));

        var state = await _lobbies.GetStateAsync(lobbyId)
            ?? throw new HubException("Lobby not found.");

        await Clients.Group(Group(lobbyId)).SendAsync("LobbyState", state);
        return state;
    }

    public async Task SetReady(Guid lobbyId, bool ready)
    {
        var playerId = Context.User!.GetPlayerId();
        var state = await _lobbies.SetReadyAsync(lobbyId, playerId, ready)
            ?? throw new HubException("Could not update ready state.");

        await Clients.Group(Group(lobbyId)).SendAsync("LobbyState", state);

        // Auto-start countdown when everyone is ready; cancel it the moment someone unreadies.
        if (state.Players.Count > 0 && state.Players.All(p => p.IsReady))
            _countdown.Start(lobbyId);
        else
            _countdown.Cancel(lobbyId);
    }

    public async Task SendMessage(Guid lobbyId, string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        if (!await _lobbies.IsMemberAsync(lobbyId, Context.User!.GetPlayerId()))
            throw new HubException("You are not a member of this lobby.");

        var trimmed = message.Trim();
        if (trimmed.Length > 500) trimmed = trimmed[..500];

        var dto = new ChatMessageDto(Context.User!.GetUsername(), trimmed, DateTime.UtcNow);
        await Clients.Group(Group(lobbyId)).SendAsync("ReceiveMessage", dto);
    }

    public async Task KickPlayer(Guid lobbyId, Guid targetPlayerId)
    {
        var playerId = Context.User!.GetPlayerId();
        var host = await _lobbies.GetHostAsync(lobbyId);
        if (host != playerId) throw new HubException("Only the host can kick players.");
        if (targetPlayerId == playerId) throw new HubException("You cannot kick yourself.");

        var state = await _lobbies.RemovePlayerAsync(lobbyId, targetPlayerId);
        _countdown.Cancel(lobbyId);

        await Clients.User(targetPlayerId.ToString()).SendAsync("Kicked", lobbyId);
        if (state is not null)
            await Clients.Group(Group(lobbyId)).SendAsync("LobbyState", state);
    }

    public async Task StartGame(Guid lobbyId)
    {
        var playerId = Context.User!.GetPlayerId();
        var host = await _lobbies.GetHostAsync(lobbyId);
        if (host != playerId)
            throw new HubException("Only the host can start the game.");

        if (!await _lobbies.AllReadyAsync(lobbyId))
            throw new HubException("All players must be ready before starting.");

        _countdown.Cancel(lobbyId);
        var session = await _sessions.CreateForLobbyAsync(lobbyId)
            ?? throw new HubException("Could not create session.");

        _log.LogInformation("Lobby {Lobby} started session {Session} (code {Code}).",
            lobbyId, session.SessionId, session.JoinCode);

        await Clients.Group(Group(lobbyId)).SendAsync("GameStarting", session);
    }

    public async Task LeaveLobby(Guid lobbyId)
    {
        var playerId = Context.User!.GetPlayerId();
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, Group(lobbyId));
        var state = await _lobbies.RemovePlayerAsync(lobbyId, playerId);
        _countdown.Cancel(lobbyId);

        await Clients.Group(Group(lobbyId)).SendAsync("PlayerLeft", playerId);
        if (state is not null)
            await Clients.Group(Group(lobbyId)).SendAsync("LobbyState", state);
    }
}
