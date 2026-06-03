using GameLobby.Api.Services;
using GameLobby.Domain.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameLobby.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/sessions")]
public class SessionsController : ControllerBase
{
    private readonly SessionService _sessions;
    private readonly LobbyService _lobbies;

    public SessionsController(SessionService sessions, LobbyService lobbies)
    {
        _sessions = sessions;
        _lobbies = lobbies;
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GameSessionDto>> Get(Guid id)
    {
        var session = await _sessions.GetAsync(id);
        return session is null ? NotFound() : Ok(session);
    }

    [HttpGet("by-code/{code}")]
    public async Task<ActionResult<GameSessionDto>> ByCode(string code)
    {
        var session = await _sessions.GetByCodeAsync(code.ToUpperInvariant());
        return session is null ? NotFound() : Ok(session);
    }

    /// <summary>Explicitly create a session for a lobby (host action; also available via LobbyHub.StartGame).</summary>
    [HttpPost("from-lobby/{lobbyId:guid}")]
    public async Task<ActionResult<GameSessionDto>> CreateFromLobby(Guid lobbyId)
    {
        var playerId = User.GetPlayerId();
        var host = await _lobbies.GetHostAsync(lobbyId);
        if (host != playerId) return Forbid();

        var session = await _sessions.CreateForLobbyAsync(lobbyId);
        return session is null ? NotFound() : Ok(session);
    }
}
