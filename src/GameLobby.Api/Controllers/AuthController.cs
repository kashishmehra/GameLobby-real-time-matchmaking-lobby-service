using GameLobby.Api.Services;
using GameLobby.Domain.Dtos;
using GameLobby.Domain.Entities;
using GameLobby.Infrastructure.Data;
using GameLobby.Infrastructure.Redis;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GameLobby.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly TokenService _tokens;
    private readonly ILeaderboardCache _leaderboard;

    public AuthController(AppDbContext db, TokenService tokens, ILeaderboardCache leaderboard)
    {
        _db = db;
        _tokens = tokens;
        _leaderboard = leaderboard;
    }

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Username) || req.Username.Length < 3)
            return BadRequest("Username must be at least 3 characters.");
        if (string.IsNullOrWhiteSpace(req.Password) || req.Password.Length < 6)
            return BadRequest("Password must be at least 6 characters.");

        var exists = await _db.Players.AnyAsync(p => p.Username == req.Username || p.Email == req.Email);
        if (exists) return Conflict("Username or email already in use.");

        var player = new Player
        {
            Username = req.Username.Trim(),
            Email = req.Email.Trim().ToLowerInvariant(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password),
            Region = string.IsNullOrWhiteSpace(req.Region) ? "us-east" : req.Region
        };
        player.Stats = new PlayerStats { PlayerId = player.Id };

        _db.Players.Add(player);
        await _db.SaveChangesAsync();

        await _leaderboard.UpsertAsync(player.Id, player.Username, player.Elo);

        return new AuthResponse(_tokens.CreateToken(player), player.Id, player.Username, player.Elo, player.Region);
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest req)
    {
        var player = await _db.Players.FirstOrDefaultAsync(p => p.Username == req.Username);
        if (player is null || !BCrypt.Net.BCrypt.Verify(req.Password, player.PasswordHash))
            return Unauthorized("Invalid username or password.");

        return new AuthResponse(_tokens.CreateToken(player), player.Id, player.Username, player.Elo, player.Region);
    }
}
