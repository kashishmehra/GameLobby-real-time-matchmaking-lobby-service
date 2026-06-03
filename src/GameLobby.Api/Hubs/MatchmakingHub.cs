using GameLobby.Api.Services;
using GameLobby.Domain.Dtos;
using GameLobby.Infrastructure.Data;
using GameLobby.Infrastructure.Redis;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace GameLobby.Api.Hubs;

[Authorize]
public class MatchmakingHub : Hub
{
    private readonly IMatchmakingQueue _queue;
    private readonly IPartyService _parties;
    private readonly AppDbContext _db;
    private readonly ILogger<MatchmakingHub> _log;

    public MatchmakingHub(
        IMatchmakingQueue queue,
        IPartyService parties,
        AppDbContext db,
        ILogger<MatchmakingHub> log)
    {
        _queue = queue;
        _parties = parties;
        _db = db;
        _log = log;
    }

    public async Task<QueueStatusDto> JoinQueue(JoinQueueRequest request)
    {
        var playerId = Context.User!.GetPlayerId();
        var mode = string.IsNullOrWhiteSpace(request.Mode) ? "ranked" : request.Mode;
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        var party = await _parties.GetByPlayerAsync(playerId);

        if (party is not null)
        {
            // Only the leader may queue the party; everyone is enqueued together.
            if (party.LeaderId != playerId)
                throw new HubException("Only the party leader can start matchmaking.");

            foreach (var m in party.Members)
            {
                await _queue.EnqueueAsync(new QueueTicket(
                    m.PlayerId, m.Username, m.Elo, party.Region, mode, now, party.PartyId));
            }
            _log.LogInformation("Party {Party} ({Count} players) joined {Mode}/{Region}.",
                party.PartyId, party.Members.Count, mode, party.Region);
        }
        else
        {
            var player = await _db.Players.FirstOrDefaultAsync(p => p.Id == playerId)
                ?? throw new HubException("Player not found.");

            await _queue.EnqueueAsync(new QueueTicket(
                player.Id, player.Username, player.Elo, player.Region, mode, now));
            _log.LogInformation("Player {Player} ({Elo}) joined {Mode}/{Region}.",
                player.Username, player.Elo, mode, player.Region);
        }

        return await _queue.GetStatusAsync(playerId);
    }

    public async Task<bool> LeaveQueue()
    {
        var playerId = Context.User!.GetPlayerId();
        var party = await _parties.GetByPlayerAsync(playerId);

        if (party is not null && party.LeaderId == playerId)
        {
            foreach (var m in party.Members)
                await _queue.CancelAsync(m.PlayerId);
            return true;
        }

        return await _queue.CancelAsync(playerId);
    }

    public async Task<QueueStatusDto> GetStatus()
    {
        var playerId = Context.User!.GetPlayerId();
        return await _queue.GetStatusAsync(playerId);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        try
        {
            var playerId = Context.User!.GetPlayerId();
            await _queue.CancelAsync(playerId);
        }
        catch { /* unauthenticated disconnects are fine */ }

        await base.OnDisconnectedAsync(exception);
    }
}
