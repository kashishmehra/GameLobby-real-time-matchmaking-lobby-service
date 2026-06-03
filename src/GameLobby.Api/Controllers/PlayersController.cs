using GameLobby.Api.Services;
using GameLobby.Domain.Dtos;
using GameLobby.Infrastructure.Data;
using GameLobby.Infrastructure.Redis;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GameLobby.Api.Controllers;

[ApiController]
[Route("api/players")]
public class PlayersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ILeaderboardCache _leaderboard;

    public PlayersController(AppDbContext db, ILeaderboardCache leaderboard)
    {
        _db = db;
        _leaderboard = leaderboard;
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<PlayerProfileDto>> Me()
    {
        var id = User.GetPlayerId();
        var player = await _db.Players.Include(p => p.Stats).FirstOrDefaultAsync(p => p.Id == id);
        return player is null ? NotFound() : Mapping.ToProfile(player);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PlayerProfileDto>> Get(Guid id)
    {
        var player = await _db.Players.Include(p => p.Stats).FirstOrDefaultAsync(p => p.Id == id);
        return player is null ? NotFound() : Mapping.ToProfile(player);
    }

    [HttpGet("{id:guid}/stats")]
    public async Task<ActionResult<PlayerStatsDto>> Stats(Guid id)
    {
        var stats = await _db.PlayerStats.FirstOrDefaultAsync(s => s.PlayerId == id);
        return stats is null ? NotFound() : Mapping.ToStats(stats);
    }

    [Authorize]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PlayerProfileDto>> Update(Guid id, UpdatePlayerRequest req)
    {
        if (User.GetPlayerId() != id) return Forbid();

        var player = await _db.Players.Include(p => p.Stats).FirstOrDefaultAsync(p => p.Id == id);
        if (player is null) return NotFound();

        if (!string.IsNullOrWhiteSpace(req.DisplayName))
        {
            var name = req.DisplayName.Trim();
            if (name.Length < 3) return BadRequest("Display name must be at least 3 characters.");
            if (await _db.Players.AnyAsync(p => p.Username == name && p.Id != id))
                return Conflict("Username already taken.");
            player.Username = name;
        }

        if (req.AvatarUrl is not null)
            player.AvatarUrl = string.IsNullOrWhiteSpace(req.AvatarUrl) ? null : req.AvatarUrl.Trim();

        await _db.SaveChangesAsync();
        await _leaderboard.UpsertAsync(player.Id, player.Username, player.Elo);
        return Mapping.ToProfile(player);
    }

    [HttpGet("{id:guid}/matches")]
    public async Task<ActionResult<IReadOnlyList<MatchHistoryItemDto>>> Matches(Guid id, [FromQuery] int count = 20)
    {
        var items = await _db.MatchResults
            .Where(r => r.PlayerId == id)
            .OrderByDescending(r => r.Session!.StartedAt)
            .Take(Math.Clamp(count, 1, 100))
            .Select(r => new MatchHistoryItemDto(
                r.SessionId,
                r.Session!.Lobby!.Mode,
                r.Session.StartedAt,
                r.Won,
                r.Kills,
                r.Deaths,
                r.EloBefore,
                r.EloAfter))
            .ToListAsync();

        return Ok(items);
    }
}
