using GameLobby.Api.Services;
using GameLobby.Domain.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameLobby.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/lobbies")]
public class LobbiesController : ControllerBase
{
    private readonly LobbyService _lobbies;

    public LobbiesController(LobbyService lobbies) => _lobbies = lobbies;

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<LobbyStateDto>> Get(Guid id)
    {
        var state = await _lobbies.GetStateAsync(id);
        return state is null ? NotFound() : Ok(state);
    }
}
