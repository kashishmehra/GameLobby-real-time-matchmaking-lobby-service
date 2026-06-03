using GameLobby.Api.Services;
using GameLobby.Domain.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameLobby.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/matches")]
public class MatchesController : ControllerBase
{
    private readonly MatchService _matches;

    public MatchesController(MatchService matches) => _matches = matches;

    /// <summary>
    /// Submit the final scoreboard for a session. Applies K/D, win/loss, playtime, recomputes Elo,
    /// and refreshes the leaderboard. (In a real game this is server-authoritative; here the client
    /// reports results to demonstrate the stats + Elo pipeline.)
    /// </summary>
    [HttpPost("result")]
    public async Task<ActionResult<IReadOnlyList<PlayerProfileDto>>> SubmitResult(SubmitMatchResultRequest req)
    {
        if (req.Results.Count == 0) return BadRequest("No results provided.");

        try
        {
            var updated = await _matches.SubmitAsync(req);
            return Ok(updated);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }
}
