using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using GameLobby.Domain.Dtos;
using GameLobby.Domain.Entities;
using GameLobby.Domain.Enums;
using GameLobby.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameLobby.Tests.Integration;

public class ApiIntegrationTests : IClassFixture<TestApiFactory>
{
    private readonly TestApiFactory _factory;

    public ApiIntegrationTests(TestApiFactory factory) => _factory = factory;

    private static async Task<AuthResponse> Register(HttpClient client, string username)
    {
        var res = await client.PostAsJsonAsync("/api/auth/register", new
        {
            username,
            email = $"{username}@test.gg",
            password = "password123",
            region = "us-east"
        });
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await res.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    private static HttpClient Auth(HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task Register_Then_Login_Works()
    {
        var client = _factory.CreateClient();
        var name = "alice_" + Guid.NewGuid().ToString("N")[..6];
        var auth = await Register(client, name);
        auth.Token.Should().NotBeNullOrEmpty();
        auth.Elo.Should().Be(1200);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { username = name, password = "password123" });
        login.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Login_WithWrongPassword_IsUnauthorized()
    {
        var client = _factory.CreateClient();
        var name = "bob_" + Guid.NewGuid().ToString("N")[..6];
        await Register(client, name);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { username = name, password = "WRONG" });
        login.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task UpdateProfile_ChangesDisplayNameAndAvatar()
    {
        var client = _factory.CreateClient();
        var auth = await Register(client, "carol_" + Guid.NewGuid().ToString("N")[..6]);
        Auth(client, auth.Token);

        var newName = "carol_renamed_" + Guid.NewGuid().ToString("N")[..4];
        var res = await client.PutAsJsonAsync($"/api/players/{auth.PlayerId}",
            new { displayName = newName, avatarUrl = "https://cdn.test/a.png" });

        res.StatusCode.Should().Be(HttpStatusCode.OK);
        var profile = await res.Content.ReadFromJsonAsync<PlayerProfileDto>();
        profile!.Username.Should().Be(newName);
        profile.AvatarUrl.Should().Be("https://cdn.test/a.png");
    }

    [Fact]
    public async Task SubmitMatchResult_UpdatesElo_Stats_And_Leaderboard()
    {
        var client = _factory.CreateClient();
        var players = new List<AuthResponse>();
        for (int i = 0; i < 4; i++)
            players.Add(await Register(client, $"mm_{Guid.NewGuid():N}".Substring(0, 14)));

        // Seed a lobby + session directly (worker is disabled in tests).
        var sessionId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var lobby = new Lobby { Mode = "ranked", Region = "us-east", MaxPlayers = 4, Status = LobbyStatus.InGame };
            foreach (var p in players)
                lobby.Players.Add(new LobbyPlayer { LobbyId = lobby.Id, PlayerId = p.PlayerId, Username = p.Username, Elo = 1200 });
            var session = new GameSession { Id = sessionId, LobbyId = lobby.Id, JoinCode = "TEST01", Status = SessionStatus.InProgress };
            db.Lobbies.Add(lobby);
            db.GameSessions.Add(session);
            await db.SaveChangesAsync();
        }

        Auth(client, players[0].Token);
        var body = new
        {
            sessionId,
            results = players.Select((p, i) => new { playerId = p.PlayerId, kills = 10, deaths = 5, won = i == 0 }).ToArray()
        };
        var res = await client.PostAsJsonAsync("/api/matches/result", body);
        res.StatusCode.Should().Be(HttpStatusCode.OK);

        var updated = await res.Content.ReadFromJsonAsync<PlayerProfileDto[]>();
        var winner = updated!.First(u => u.Id == players[0].PlayerId);
        winner.Elo.Should().BeGreaterThan(1200);
        winner.Wins.Should().Be(1);
        updated!.Where(u => u.Id != players[0].PlayerId).Should().OnlyContain(u => u.Elo < 1200);

        // Match history records the game.
        var history = await client.GetFromJsonAsync<MatchHistoryItemDto[]>($"/api/players/{players[0].PlayerId}/matches");
        history!.Should().ContainSingle().Which.Won.Should().BeTrue();

        // Leaderboard reflects the winner on top among these players.
        var board = await client.GetFromJsonAsync<LeaderboardEntryDto[]>("/api/leaderboard?count=500");
        board!.First(e => e.PlayerId == players[0].PlayerId).Elo.Should().Be(winner.Elo);
    }

}

/// <summary>Factory with a deliberately tiny rate limit so we can prove throttling kicks in.</summary>
public class LowRateLimitFactory : TestApiFactory
{
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("RateLimiting:PermitLimit", "5"); // later setting wins
    }
}

public class RateLimitTests : IClassFixture<LowRateLimitFactory>
{
    private readonly LowRateLimitFactory _factory;
    public RateLimitTests(LowRateLimitFactory factory) => _factory = factory;

    [Fact]
    public async Task RateLimiter_Returns429_AfterExceedingLimit()
    {
        var client = _factory.CreateClient();
        int ok = 0, tooMany = 0;
        for (int i = 0; i < 20; i++)
        {
            var res = await client.GetAsync("/api/leaderboard?count=1");
            if (res.StatusCode == HttpStatusCode.OK) ok++;
            else if (res.StatusCode == HttpStatusCode.TooManyRequests) tooMany++;
        }
        ok.Should().BeLessThanOrEqualTo(5);
        tooMany.Should().BeGreaterThan(0, "requests beyond the limit should be throttled");
    }
}
