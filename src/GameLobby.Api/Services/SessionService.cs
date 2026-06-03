using GameLobby.Domain.Dtos;
using GameLobby.Domain.Entities;
using GameLobby.Domain.Enums;
using GameLobby.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GameLobby.Api.Services;

public class SessionService
{
    private readonly AppDbContext _db;

    public SessionService(AppDbContext db) => _db = db;

    /// <summary>Creates (or returns the existing) session for a lobby and flags the lobby in-game.</summary>
    public async Task<GameSessionDto?> CreateForLobbyAsync(Guid lobbyId)
    {
        var lobby = await _db.Lobbies
            .Include(l => l.Session)
            .Include(l => l.Players)
            .FirstOrDefaultAsync(l => l.Id == lobbyId);
        if (lobby is null) return null;

        if (lobby.Session is not null)
            return Mapping.ToSession(lobby.Session);

        var session = new GameSession
        {
            LobbyId = lobby.Id,
            JoinCode = await GenerateUniqueCodeAsync(),
            Status = SessionStatus.InProgress
        };
        lobby.Status = LobbyStatus.InGame;

        _db.GameSessions.Add(session);
        await _db.SaveChangesAsync();
        return Mapping.ToSession(session);
    }

    public async Task<GameSessionDto?> GetByCodeAsync(string joinCode)
    {
        var session = await _db.GameSessions.FirstOrDefaultAsync(s => s.JoinCode == joinCode);
        return session is null ? null : Mapping.ToSession(session);
    }

    public async Task<GameSessionDto?> GetAsync(Guid sessionId)
    {
        var session = await _db.GameSessions.FindAsync(sessionId);
        return session is null ? null : Mapping.ToSession(session);
    }

    private async Task<string> GenerateUniqueCodeAsync()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no ambiguous chars
        for (int attempt = 0; attempt < 10; attempt++)
        {
            var code = string.Concat(Enumerable.Range(0, 6)
                .Select(_ => alphabet[Random.Shared.Next(alphabet.Length)]));
            if (!await _db.GameSessions.AnyAsync(s => s.JoinCode == code))
                return code;
        }
        return Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
    }
}
