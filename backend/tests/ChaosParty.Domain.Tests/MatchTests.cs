using ChaosParty.Domain.Entities;
using ChaosParty.Domain.Enums;
using ChaosParty.Domain.Exceptions;
using ChaosParty.Domain.Services;

namespace ChaosParty.Domain.Tests;

public class MatchTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);

    private static (Match Match, List<Guid> PlayerIds) CreateStartedMatch(int playerCount = 4)
    {
        var hostId = Guid.NewGuid();
        var room = Room.Create("MCH001", hostId, "Player 1", Now);
        room.SetReady(hostId, true);

        var ids = new List<Guid> { hostId };
        for (var i = 2; i <= playerCount; i++)
        {
            var id = Guid.NewGuid();
            ids.Add(id);
            room.Join(id, $"Player {i}", Now);
            room.SetReady(id, true);
        }

        room.Start(hostId);
        var match = Match.CreateFromRoom(room, seed: 42, startedAt: Now);
        return (match, ids);
    }

    [Fact]
    public void ScoringTable_TieForFirstPlace_ShouldSplitAverageOfFirstAndSecond()
    {
        var p1 = Guid.NewGuid();
        var p2 = Guid.NewGuid();
        var p3 = Guid.NewGuid();

        var cp = ScoringTable.CalculateRoundCp(new Dictionary<Guid, decimal?>
        {
            [p1] = 100m,
            [p2] = 100m,
            [p3] = 50m
        });

        Assert.Equal(87.5m, cp[p1]);
        Assert.Equal(87.5m, cp[p2]);
        Assert.Equal(55m, cp[p3]);
    }

    [Fact]
    public void ScoringTable_NullRawScore_ShouldReceiveZeroCp()
    {
        var p1 = Guid.NewGuid();
        var p2 = Guid.NewGuid();

        var cp = ScoringTable.CalculateRoundCp(new Dictionary<Guid, decimal?>
        {
            [p1] = 100m,
            [p2] = null
        });

        Assert.Equal(100m, cp[p1]);
        Assert.Equal(0m, cp[p2]);
    }

    [Fact]
    public void MatchLifecycle_SixMainRoundsAndFinal_ShouldCompleteAndRankWinner()
    {
        var (match, ids) = CreateStartedMatch(4);
        match.StartFirstRound();

        for (var round = 1; round <= 6; round++)
        {
            Assert.Equal(round, match.CurrentRoundNumber);
            Assert.Equal(MatchStatus.RoundActive, match.Status);

            match.LockCurrentRound();
            match.ResolveRoundWithRawScores(new Dictionary<Guid, decimal?>
            {
                [ids[0]] = 100m,
                [ids[1]] = 80m,
                [ids[2]] = 60m,
                [ids[3]] = 40m
            }, Now.AddMinutes(round));

            Assert.Equal(MatchStatus.RoundResults, match.Status);
            match.AdvanceToNextStage();
        }

        Assert.Equal(Match.FinalRoundNumber, match.CurrentRoundNumber);
        Assert.Equal(MatchStatus.FinalActive, match.Status);

        match.LockCurrentRound();
        match.ResolveRoundWithRawScores(new Dictionary<Guid, decimal?>
        {
            [ids[0]] = 100m,
            [ids[1]] = 80m,
            [ids[2]] = 60m,
            [ids[3]] = 40m
        }, Now.AddMinutes(10));

        Assert.Equal(MatchStatus.Completed, match.Status);

        var leaderboard = match.GetFinalLeaderboard();
        Assert.Equal(ids[0], leaderboard[0].PlayerId);
        Assert.Equal(700m, leaderboard[0].TotalCp);
    }

    [Fact]
    public void JailPlayer_SecondTimeInSameMatch_ShouldThrow()
    {
        var (match, ids) = CreateStartedMatch(4);
        match.StartFirstRound();
        match.LockCurrentRound();

        match.JailPlayer(ids[1]);
        Assert.Equal(MatchPlayerStatus.Jailed, match.Players.First(p => p.PlayerId == ids[1]).Status);

        Assert.Throws<DomainException>(() => match.JailPlayer(ids[1]));
    }

    [Fact]
    public void ActivePlayersDropBelowTwo_ShouldPauseAndResumeOnReconnect()
    {
        var (match, ids) = CreateStartedMatch(4);
        match.StartFirstRound();

        match.MarkPlayerDisconnected(ids[1]);
        match.MarkPlayerDisconnected(ids[2]);
        Assert.Equal(MatchStatus.RoundActive, match.Status);

        match.MarkPlayerDisconnected(ids[3]);
        Assert.Equal(MatchStatus.Paused, match.Status);

        match.ReconnectPlayer(ids[3]);
        Assert.Equal(MatchStatus.RoundActive, match.Status);
    }
}