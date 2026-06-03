using System.Net.Http.Json;
using FluentAssertions;
using GameLobby.Domain.Dtos;
using GameLobby.Domain.Entities;
using GameLobby.Domain.Enums;
using GameLobby.Infrastructure.Data;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GameLobby.Tests.Integration;

public class LobbyHubTests : IClassFixture<TestApiFactory>
{
    private readonly TestApiFactory _factory;

    public LobbyHubTests(TestApiFactory factory) => _factory = factory;

    private HubConnection BuildHub(string path, string token)
        => new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, path), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();

    private async Task<AuthResponse> Register(System.Net.Http.HttpClient client, string username)
    {
        var res = await client.PostAsJsonAsync("/api/auth/register", new
        {
            username,
            email = $"{username}@test.gg",
            password = "password123",
            region = "us-east"
        });
        return (await res.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    [Fact]
    public async Task SetReady_BroadcastsLobbyState_ToOtherMembers()
    {
        var client = _factory.CreateClient();
        var a = await Register(client, "hub_a_" + Guid.NewGuid().ToString("N")[..6]);
        var b = await Register(client, "hub_b_" + Guid.NewGuid().ToString("N")[..6]);

        var lobbyId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var lobby = new Lobby { Id = lobbyId, Mode = "ranked", Region = "us-east", MaxPlayers = 2, Status = LobbyStatus.Forming };
            lobby.Players.Add(new LobbyPlayer { LobbyId = lobbyId, PlayerId = a.PlayerId, Username = a.Username, Elo = 1200, IsHost = true });
            lobby.Players.Add(new LobbyPlayer { LobbyId = lobbyId, PlayerId = b.PlayerId, Username = b.Username, Elo = 1200 });
            db.Lobbies.Add(lobby);
            await db.SaveChangesAsync();
        }

        var connA = BuildHub("/hubs/lobby", a.Token);
        var connB = BuildHub("/hubs/lobby", b.Token);

        var readySeen = new TaskCompletionSource<LobbyStateDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        connA.On<LobbyStateDto>("LobbyState", state =>
        {
            if (state.Players.Any(p => p.PlayerId == b.PlayerId && p.IsReady))
                readySeen.TrySetResult(state);
        });

        await connA.StartAsync();
        await connB.StartAsync();
        await connA.InvokeAsync("JoinLobby", lobbyId);
        await connB.InvokeAsync("JoinLobby", lobbyId);

        await connB.InvokeAsync("SetReady", lobbyId, true);

        var completed = await Task.WhenAny(readySeen.Task, Task.Delay(TimeSpan.FromSeconds(10)));
        completed.Should().Be(readySeen.Task, "player A should receive a LobbyState showing player B as ready");

        var finalState = await readySeen.Task;
        finalState.Players.Should().Contain(p => p.PlayerId == b.PlayerId && p.IsReady);

        await connA.DisposeAsync();
        await connB.DisposeAsync();
    }

    [Fact]
    public async Task ChatMessage_IsBroadcastToLobby()
    {
        var client = _factory.CreateClient();
        var a = await Register(client, "chat_a_" + Guid.NewGuid().ToString("N")[..6]);
        var b = await Register(client, "chat_b_" + Guid.NewGuid().ToString("N")[..6]);

        var lobbyId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var lobby = new Lobby { Id = lobbyId, Mode = "ranked", Region = "us-east", MaxPlayers = 2 };
            lobby.Players.Add(new LobbyPlayer { LobbyId = lobbyId, PlayerId = a.PlayerId, Username = a.Username, Elo = 1200, IsHost = true });
            lobby.Players.Add(new LobbyPlayer { LobbyId = lobbyId, PlayerId = b.PlayerId, Username = b.Username, Elo = 1200 });
            db.Lobbies.Add(lobby);
            await db.SaveChangesAsync();
        }

        var connA = BuildHub("/hubs/lobby", a.Token);
        var connB = BuildHub("/hubs/lobby", b.Token);

        var msgSeen = new TaskCompletionSource<ChatMessageDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        connA.On<ChatMessageDto>("ReceiveMessage", m => msgSeen.TrySetResult(m));

        await connA.StartAsync();
        await connB.StartAsync();
        await connA.InvokeAsync("JoinLobby", lobbyId);
        await connB.InvokeAsync("JoinLobby", lobbyId);

        await connB.InvokeAsync("SendMessage", lobbyId, "gg wp");

        var completed = await Task.WhenAny(msgSeen.Task, Task.Delay(TimeSpan.FromSeconds(10)));
        completed.Should().Be(msgSeen.Task);
        var msg = await msgSeen.Task;
        msg.Message.Should().Be("gg wp");
        msg.Sender.Should().Be(b.Username);

        await connA.DisposeAsync();
        await connB.DisposeAsync();
    }
}
