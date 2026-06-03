using GameLobby.Infrastructure.Data;
using GameLobby.Infrastructure.Redis;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using StackExchange.Redis;

namespace GameLobby.Tests.Integration;

/// <summary>
/// Boots the real API in-memory, swapping SQL Server for EF InMemory and Redis-backed services
/// for in-memory fakes, so integration + SignalR tests run with no external infrastructure.
/// </summary>
public class TestApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = "gamelobby-tests-" + Guid.NewGuid();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("Matchmaking:SeedDemoPlayers", "false");
        // Keep the limiter out of the way for functional tests; exercised separately.
        builder.UseSetting("RateLimiting:PermitLimit", "1000000");

        builder.ConfigureServices(services =>
        {
            // Replace SQL Server DbContext with an isolated in-memory database.
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();
            services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(_dbName));

            // Replace Redis-backed services with in-memory fakes.
            services.RemoveAll<IMatchmakingQueue>();
            services.RemoveAll<ILeaderboardCache>();
            services.RemoveAll<IPartyService>();
            services.RemoveAll<IConnectionMultiplexer>();
            services.AddSingleton<IMatchmakingQueue, InMemoryMatchmakingQueue>();
            services.AddSingleton<ILeaderboardCache, InMemoryLeaderboardCache>();
            services.AddSingleton<IPartyService, InMemoryPartyService>();

            // The matchmaking worker is not needed for these tests.
            services.RemoveAll<IHostedService>();
        });
    }
}
