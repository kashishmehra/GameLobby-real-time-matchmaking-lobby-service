using GameLobby.Domain.Dtos;
using GameLobby.Domain.Entities;
using GameLobby.Domain.Enums;
using GameLobby.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GameLobby.Api.Services;

public class MatchmakingService
{
    private readonly AppDbContext _db;

    public MatchmakingService(AppDbContext db) => _db = db;

    /// <summary>
    /// Persists a lobby for a matched group of queue tickets. The longest-waiting player becomes host.
    /// </summary>
    public async Task<LobbyStateDto> CreateLobbyAsync(string mode, string region, IReadOnlyList<QueueTicket> group)
    {
        var ordered = group.OrderBy(t => t.EnqueuedAtUnixMs).ToList();
        var avgElo = (int)Math.Round(ordered.Average(t => t.Elo));

        var lobby = new Lobby
        {
            Mode = mode,
            Region = region,
            Status = LobbyStatus.Forming,
            MaxPlayers = ordered.Count,
            AverageElo = avgElo
        };

        for (int i = 0; i < ordered.Count; i++)
        {
            var t = ordered[i];
            lobby.Players.Add(new LobbyPlayer
            {
                LobbyId = lobby.Id,
                PlayerId = t.PlayerId,
                Username = t.Username,
                Elo = t.Elo,
                IsHost = i == 0,
                IsReady = false
            });
        }

        _db.Lobbies.Add(lobby);
        await _db.SaveChangesAsync();

        return Mapping.ToState(lobby);
    }
}
