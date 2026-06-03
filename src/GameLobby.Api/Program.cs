using System.Text;
using System.Threading.RateLimiting;
using GameLobby.Api.Configuration;
using GameLobby.Api.Hubs;
using GameLobby.Api.Matchmaking;
using GameLobby.Api.Services;
using GameLobby.Infrastructure.Data;
using GameLobby.Infrastructure.Redis;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Prometheus;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

// ---------- Options ----------
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.Section));
builder.Services.Configure<MatchmakingOptions>(builder.Configuration.GetSection(MatchmakingOptions.Section));
var jwt = builder.Configuration.GetSection(JwtOptions.Section).Get<JwtOptions>()!;

// ---------- Database (SQL Server) ----------
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseSqlServer(builder.Configuration.GetConnectionString("SqlServer"),
        sql => sql.EnableRetryOnFailure()));

// ---------- Redis ----------
var redisConn = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
var redisOptions = ConfigurationOptions.Parse(redisConn);
redisOptions.AbortOnConnectFail = false;
builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisOptions));
builder.Services.AddSingleton<IMatchmakingQueue, RedisMatchmakingQueue>();
builder.Services.AddSingleton<ILeaderboardCache, RedisLeaderboardCache>();
builder.Services.AddSingleton<IPartyService, RedisPartyService>();

// ---------- App services ----------
builder.Services.AddHttpClient();
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<LobbyService>();
builder.Services.AddScoped<SessionService>();
builder.Services.AddScoped<MatchService>();
builder.Services.AddScoped<MatchmakingService>();
builder.Services.AddSingleton<LobbyCountdownService>();
builder.Services.AddSingleton<WebhookNotifier>();

// ---------- Matchmaking worker ----------
builder.Services.AddHostedService<MatchmakingWorker>();

// ---------- AuthN / AuthZ ----------
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key))
        };

        // Allow SignalR to pass the JWT via the access_token query string on the hub handshake.
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                    context.Token = accessToken;
                return Task.CompletedTask;
            }
        };
    });
builder.Services.AddAuthorization();

// ---------- Rate limiting (default 100 req/min per user or IP, applied to REST controllers) ----------
var permitLimit = builder.Configuration.GetValue("RateLimiting:PermitLimit", 100);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("api", httpContext =>
    {
        var key = httpContext.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                  ?? httpContext.Connection.RemoteIpAddress?.ToString()
                  ?? "anonymous";
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });
});

// ---------- CORS ----------
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? new[] { "http://localhost:5173" };
builder.Services.AddCors(o => o.AddPolicy("client", p => p
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

// ---------- MVC + SignalR + Swagger + Health ----------
builder.Services.AddControllers();
builder.Services.AddSignalR();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHealthChecks();

var app = builder.Build();

// ---------- Migrate + seed (with retry while SQL Server warms up) ----------
await InitializeDatabaseAsync(app);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseRouting();
app.UseHttpMetrics(); // Prometheus per-request metrics
app.UseCors("client");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers().RequireRateLimiting("api");
app.MapHub<MatchmakingHub>("/hubs/matchmaking");
app.MapHub<LobbyHub>("/hubs/lobby");
app.MapHub<PartyHub>("/hubs/party");
app.MapHealthChecks("/health");
app.MapMetrics(); // /metrics for Prometheus scraping
app.MapGet("/", () => Results.Ok(new { service = "GameLobby", status = "ok" }));

app.Run();

static async Task InitializeDatabaseAsync(WebApplication app)
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var leaderboard = scope.ServiceProvider.GetRequiredService<ILeaderboardCache>();
    var mmOptions = app.Configuration.GetSection(MatchmakingOptions.Section).Get<MatchmakingOptions>()!;

    const int maxAttempts = 10;
    for (int attempt = 1; attempt <= maxAttempts; attempt++)
    {
        try
        {
            if (db.Database.IsRelational())
                await db.Database.MigrateAsync();
            else
                await db.Database.EnsureCreatedAsync(); // e.g. in-memory provider for tests

            if (mmOptions.SeedDemoPlayers)
                await DbSeeder.SeedAsync(db, leaderboard, logger);
            logger.LogInformation("Database ready.");
            return;
        }
        catch (Exception ex) when (attempt < maxAttempts)
        {
            logger.LogWarning("Database not ready (attempt {Attempt}/{Max}): {Message}. Retrying in 3s...",
                attempt, maxAttempts, ex.Message);
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }
}

public partial class Program { }
