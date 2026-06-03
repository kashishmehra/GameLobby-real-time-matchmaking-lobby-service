using GameLobby.Domain.Dtos;
using GameLobby.Infrastructure.Redis;
using Microsoft.AspNetCore.Mvc;

namespace GameLobby.Api.Controllers;

[ApiController]
[Route("api/leaderboard")]
public class LeaderboardController : ControllerBase
{
    private readonly ILeaderboardCache _leaderboard;

    public LeaderboardController(ILeaderboardCache leaderboard) => _leaderboard = leaderboard;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LeaderboardEntryDto>>> Top([FromQuery] int count = 100)
        => Ok(await _leaderboard.GetTopAsync(Math.Clamp(count, 1, 500)));

    [HttpGet("weekly")]
    public async Task<ActionResult<IReadOnlyList<LeaderboardEntryDto>>> Weekly([FromQuery] int count = 100)
        => Ok(await _leaderboard.GetWeeklyTopAsync(Math.Clamp(count, 1, 500)));

    [HttpGet("{playerId:guid}")]
    public async Task<ActionResult<LeaderboardEntryDto>> Player(Guid playerId)
    {
        var entry = await _leaderboard.GetPlayerAsync(playerId);
        return entry is null ? NotFound() : Ok(entry);
    }
}
