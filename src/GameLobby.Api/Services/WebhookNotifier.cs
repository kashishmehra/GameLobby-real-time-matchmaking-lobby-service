using GameLobby.Api.Configuration;
using GameLobby.Domain.Dtos;
using Microsoft.Extensions.Options;

namespace GameLobby.Api.Services;

/// <summary>Fire-and-forget webhook fired when a match is formed (e.g. notify an external service).</summary>
public class WebhookNotifier
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly MatchmakingOptions _opt;
    private readonly ILogger<WebhookNotifier> _log;

    public WebhookNotifier(IHttpClientFactory httpFactory, IOptions<MatchmakingOptions> opt, ILogger<WebhookNotifier> log)
    {
        _httpFactory = httpFactory;
        _opt = opt.Value;
        _log = log;
    }

    public async Task NotifyMatchFoundAsync(MatchFoundDto match)
    {
        if (string.IsNullOrWhiteSpace(_opt.MatchWebhookUrl)) return;

        try
        {
            using var client = _httpFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(5);
            await client.PostAsJsonAsync(_opt.MatchWebhookUrl, new
            {
                @event = "match.found",
                match.LobbyId,
                match.Mode,
                match.Region,
                match.AverageElo,
                playerCount = match.Players.Count,
                timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _log.LogWarning("Match webhook failed: {Message}", ex.Message);
        }
    }
}
