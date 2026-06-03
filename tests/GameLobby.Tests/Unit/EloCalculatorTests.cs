using FluentAssertions;
using GameLobby.Domain.Services;
using Xunit;

namespace GameLobby.Tests.Unit;

public class EloCalculatorTests
{
    [Fact]
    public void ExpectedScore_IsHalf_ForEqualRatings()
    {
        EloCalculator.ExpectedScore(1200, 1200).Should().BeApproximately(0.5, 0.0001);
    }

    [Fact]
    public void ExpectedScore_FavorsHigherRatedPlayer()
    {
        EloCalculator.ExpectedScore(1600, 1200).Should().BeGreaterThan(0.5);
        EloCalculator.ExpectedScore(1200, 1600).Should().BeLessThan(0.5);
    }

    [Fact]
    public void Apply_WinAgainstEqual_GainsHalfOfK()
    {
        // expected 0.5, win -> +K*(1-0.5) = +16 with K=32
        EloCalculator.Apply(1200, 1200, won: true).Should().Be(1216);
    }

    [Fact]
    public void Apply_LossAgainstEqual_LosesHalfOfK()
    {
        EloCalculator.Apply(1200, 1200, won: false).Should().Be(1184);
    }

    [Fact]
    public void Apply_IsZeroSum_ForEqualRatings()
    {
        int winnerDelta = EloCalculator.Apply(1200, 1200, true) - 1200;
        int loserDelta = EloCalculator.Apply(1200, 1200, false) - 1200;
        (winnerDelta + loserDelta).Should().Be(0);
    }

    [Fact]
    public void Apply_BeatingHigherRated_GainsMoreThanBeatingLower()
    {
        int vsStronger = EloCalculator.Apply(1200, 1600, true) - 1200;
        int vsWeaker = EloCalculator.Apply(1200, 800, true) - 1200;
        vsStronger.Should().BeGreaterThan(vsWeaker);
    }

    [Fact]
    public void Apply_NeverGoesNegative()
    {
        EloCalculator.Apply(0, 2000, won: false).Should().BeGreaterThanOrEqualTo(0);
    }

    [Theory]
    [InlineData(1200, "1200-1400")]
    [InlineData(1399, "1200-1400")]
    [InlineData(1400, "1400-1600")]
    [InlineData(950, "800-1000")]
    public void BucketKey_GroupsInto200WideBands(int elo, string expected)
    {
        EloCalculator.BucketKey(elo).Should().Be(expected);
    }
}
