using FluentAssertions;
using GameLobby.Domain.Dtos;
using GameLobby.Domain.Services;
using Xunit;

namespace GameLobby.Tests.Unit;

public class MatchGroupingTests
{
    private static readonly MatchmakingParameters P = new(
        PlayersPerMatch: 4, BaseEloRange: 50, EloRangeGrowthPerSecond: 20, MaxEloRange: 400);

    private const long Now = 1_000_000_000_000;

    private static QueueTicket Ticket(int elo, int waitedSeconds = 0, Guid? party = null)
        => new(Guid.NewGuid(), $"p{elo}", elo, "us-east", "ranked", Now - waitedSeconds * 1000L, party);

    [Fact]
    public void FourClosePlayers_FormOneMatch()
    {
        var tickets = new[] { Ticket(1200), Ticket(1210), Ticket(1220), Ticket(1230) };
        var matches = MatchGrouping.FormGroups(tickets, P, Now);

        matches.Should().HaveCount(1);
        matches[0].Should().HaveCount(4);
    }

    [Fact]
    public void NotEnoughPlayers_FormsNoMatch()
    {
        var tickets = new[] { Ticket(1200), Ticket(1210), Ticket(1220) };
        MatchGrouping.FormGroups(tickets, P, Now).Should().BeEmpty();
    }

    [Fact]
    public void EightClosePlayers_FormTwoMatches()
    {
        var tickets = Enumerable.Range(0, 8).Select(i => Ticket(1200 + i)).ToArray();
        MatchGrouping.FormGroups(tickets, P, Now).Should().HaveCount(2);
    }

    [Fact]
    public void WideSpread_NoWait_DoesNotMatch()
    {
        var tickets = new[] { Ticket(1000), Ticket(1100), Ticket(1200), Ticket(1300) };
        MatchGrouping.FormGroups(tickets, P, Now).Should().BeEmpty();
    }

    [Fact]
    public void WideSpread_AfterLongWait_MatchesDueToWidening()
    {
        // spread 300; base range 50 (no match) but after 60s the allowed range grows past 300.
        var tickets = new[]
        {
            Ticket(1000, waitedSeconds: 60),
            Ticket(1100, waitedSeconds: 60),
            Ticket(1200, waitedSeconds: 60),
            Ticket(1300, waitedSeconds: 60),
        };
        MatchGrouping.FormGroups(tickets, P, Now).Should().HaveCount(1);
    }

    [Fact]
    public void Party_StaysTogether_InFormedMatch()
    {
        var partyId = Guid.NewGuid();
        var tickets = new[]
        {
            Ticket(1200, party: partyId),
            Ticket(1205, party: partyId),
            Ticket(1198),
            Ticket(1202),
            Ticket(1210),
            Ticket(1190),
        };

        var matches = MatchGrouping.FormGroups(tickets, P, Now);
        matches.Should().HaveCount(1);

        foreach (var match in matches)
        {
            int partyMembers = match.Count(t => t.PartyId == partyId);
            // Either the whole party is in this match, or none of it — never split.
            partyMembers.Should().Match(n => n == 0 || n == 2);
        }
    }

    [Fact]
    public void OversizedParty_IsExcluded()
    {
        var bigParty = Guid.NewGuid();
        // Party of 5 cannot fit a 4-player match; remaining solos are too few alone.
        var tickets = Enumerable.Range(0, 5).Select(i => Ticket(1200 + i, party: bigParty)).ToArray();
        MatchGrouping.FormGroups(tickets, P, Now).Should().BeEmpty();
    }
}
