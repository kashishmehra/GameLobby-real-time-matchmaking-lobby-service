using GameLobby.Domain.Dtos;
using GameLobby.Domain.Enums;
using GameLobby.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GameLobby.Api.Services;

public class LobbyService
{
    private readonly AppDbContext _db;

    public LobbyService(AppDbContext db) => _db = db;

    public async Task<LobbyStateDto?> GetStateAsync(Guid lobbyId)
    {
        var lobby = await _db.Lobbies
            .Include(l => l.Players)
            .FirstOrDefaultAsync(l => l.Id == lobbyId);
        return lobby is null ? null : Mapping.ToState(lobby);
    }

    public async Task<bool> IsMemberAsync(Guid lobbyId, Guid playerId)
        => await _db.LobbyPlayers.AnyAsync(p => p.LobbyId == lobbyId && p.PlayerId == playerId);

    public async Task<LobbyStateDto?> SetReadyAsync(Guid lobbyId, Guid playerId, bool ready)
    {
        var lobby = await _db.Lobbies
            .Include(l => l.Players)
            .FirstOrDefaultAsync(l => l.Id == lobbyId);
        if (lobby is null) return null;

        var member = lobby.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (member is null) return null;

        member.IsReady = ready;

        if (lobby.Status == LobbyStatus.Forming && lobby.Players.All(p => p.IsReady))
            lobby.Status = LobbyStatus.Ready;
        else if (lobby.Status == LobbyStatus.Ready && lobby.Players.Any(p => !p.IsReady))
            lobby.Status = LobbyStatus.Forming;

        await _db.SaveChangesAsync();
        return Mapping.ToState(lobby);
    }

    public async Task<LobbyStateDto?> RemovePlayerAsync(Guid lobbyId, Guid playerId)
    {
        var lobby = await _db.Lobbies
            .Include(l => l.Players)
            .FirstOrDefaultAsync(l => l.Id == lobbyId);
        if (lobby is null) return null;

        var member = lobby.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (member is null) return Mapping.ToState(lobby);

        bool wasHost = member.IsHost;
        lobby.Players.Remove(member);
        _db.LobbyPlayers.Remove(member);

        // Promote a new host if needed.
        if (wasHost && lobby.Players.Count > 0 && lobby.Players.All(p => !p.IsHost))
            lobby.Players.OrderBy(p => p.JoinedAt).First().IsHost = true;

        await _db.SaveChangesAsync();
        return Mapping.ToState(lobby);
    }

    public async Task<bool> AllReadyAsync(Guid lobbyId)
    {
        var players = await _db.LobbyPlayers.Where(p => p.LobbyId == lobbyId).ToListAsync();
        return players.Count > 0 && players.All(p => p.IsReady);
    }

    public async Task<Guid?> GetHostAsync(Guid lobbyId)
    {
        var host = await _db.LobbyPlayers.FirstOrDefaultAsync(p => p.LobbyId == lobbyId && p.IsHost);
        return host?.PlayerId;
    }
}
