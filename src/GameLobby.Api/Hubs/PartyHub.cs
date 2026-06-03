using GameLobby.Api.Configuration;
using GameLobby.Api.Services;
using GameLobby.Domain.Dtos;
using GameLobby.Infrastructure.Data;
using GameLobby.Infrastructure.Redis;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GameLobby.Api.Hubs;

[Authorize]
public class PartyHub : Hub
{
    private readonly IPartyService _parties;
    private readonly AppDbContext _db;
    private readonly MatchmakingOptions _opt;

    public PartyHub(IPartyService parties, AppDbContext db, IOptions<MatchmakingOptions> opt)
    {
        _parties = parties;
        _db = db;
        _opt = opt.Value;
    }

    public async Task<PartyStateDto> CreateParty()
    {
        var player = await CurrentPlayer();
        var party = await _parties.CreateAsync(player.Id, player.Username, player.Elo, player.Region, _opt.PlayersPerMatch);
        await Broadcast(party);
        return party;
    }

    public async Task<PartyStateDto> JoinParty(JoinPartyRequest request)
    {
        var player = await CurrentPlayer();
        var party = await _parties.JoinAsync(request.InviteCode, player.Id, player.Username, player.Elo)
            ?? throw new HubException("Party not found or invite code invalid.");
        await Broadcast(party);
        return party;
    }

    public async Task LeaveParty()
    {
        var playerId = Context.User!.GetPlayerId();
        var remaining = await _parties.LeaveAsync(playerId);
        await Clients.User(playerId.ToString()).SendAsync("PartyDisbanded");
        if (remaining is not null) await Broadcast(remaining);
    }

    public Task<PartyStateDto?> GetParty()
        => _parties.GetByPlayerAsync(Context.User!.GetPlayerId());

    private async Task Broadcast(PartyStateDto party)
    {
        foreach (var m in party.Members)
            await Clients.User(m.PlayerId.ToString()).SendAsync("PartyState", party);
    }

    private async Task<Domain.Entities.Player> CurrentPlayer()
    {
        var id = Context.User!.GetPlayerId();
        return await _db.Players.FirstOrDefaultAsync(p => p.Id == id)
            ?? throw new HubException("Player not found.");
    }
}
