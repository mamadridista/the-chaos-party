using ChaosParty.Domain.Entities;
using ChaosParty.Domain.Enums;
using ChaosParty.Domain.Exceptions;
using ChaosParty.Domain.MiniGames.Arcade;
using ChaosParty.Domain.Social;

namespace ChaosParty.Domain.Tests;

public class ShowdownV2Tests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);

    private static (Room Room, List<Guid> PlayerIds, Dictionary<Guid, string> Names) CreateReadyRoom(int count = 4)
    {
        var hostId = Guid.NewGuid();
        var room = Room.Create("V2TEST", hostId, "Player 1", Now);
        room.SetReady(hostId, true);
        var ids = new List<Guid> { hostId };
        var names = new Dictionary<Guid, string> { [hostId] = "Player 1" };

        for (var i = 2; i <= count; i++)
        {
            var id = Guid.NewGuid();
            ids.Add(id);
            names[id] = $"Player {i}";
            room.Join(id, names[id], Now);
            room.SetReady(id, true);
        }

        room.Start(hostId);
        return (room, ids, names);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(10)]
    public void Match_ConfigurableRounds_4To10_ShouldCompleteAtConfiguredRound(int totalRounds)
    {
        var (room, ids, _) = CreateReadyRoom(4);
        var match = Match.CreateFromRoom(room, seed: 99, startedAt: Now, totalRounds: totalRounds);
        match.StartFirstRound();

        for (var r = 1; r <= totalRounds; r++)
        {
            Assert.Equal(r, match.CurrentRoundNumber);
            match.LockCurrentRound();
            match.ResolveRoundWithRawScores(ids.ToDictionary(id => id, id => (decimal?)50m), Now.AddMinutes(r));
            if (r < totalRounds)
                match.AdvanceToNextStage();
        }

        Assert.Equal(MatchStatus.Completed, match.Status);
        Assert.Equal(totalRounds, match.TotalRounds);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(11)]
    public void Match_InvalidRoundCount_ShouldThrow(int badRounds)
    {
        var (room, _, _) = CreateReadyRoom(4);
        Assert.Throws<DomainException>(() => Match.CreateFromRoom(room, 1, Now, badRounds));
    }

    [Fact]
    public void PermanentCatalog_ShouldHave10RolesAnd8Missions()
    {
        Assert.Equal(10, PermanentSocialCatalog.AllRoles.Count);
        Assert.Equal(8, PermanentSocialCatalog.AllMissions.Count);
        var monkey = PermanentSocialCatalog.GetRoleSpec(PermanentCharacterRole.PartyMonkey);
        Assert.Equal("PARTY_LINK", monkey.PowerCode);
    }

    [Fact]
    public void HotPotato_PassShouldChangePhaseCodeForTimerResetAndBlockImmediatePingPong()
    {
        var (_, ids, names) = CreateReadyRoom(4);
        var game = new HotPotatoGame(ids, names, seed: 42);
        var snap1 = game.GetPublicSnapshot();
        var holder1 = snap1.ActiveActorIds[0];
        var nextTarget = ids.First(id => id != holder1);

        game.SubmitAction(new ArcadeActionInput(holder1, "SUBMIT", Choice: "پاس سریع", TargetPlayerId: nextTarget));
        var snap2 = game.GetPublicSnapshot();

        Assert.NotEqual(snap1.PhaseCode, snap2.PhaseCode);
        if (!game.IsCompleted && snap2.PhaseCode.StartsWith("ACTIVE"))
        {
            Assert.Throws<DomainException>(() =>
                game.SubmitAction(new ArcadeActionInput(nextTarget, "SUBMIT", Choice: "پاس سریع", TargetPlayerId: holder1)));
        }
    }

    [Fact]
    public void ChaosCourt_SubRound2_ShouldPickFreshDefendantsWhen4Players()
    {
        var (_, ids, names) = CreateReadyRoom(4);
        var game = new ChaosCourtGame(ids, names, ["Case 1", "Case 2"], seed: 7);
        var pair1 = game.GetPublicSnapshot().Pairs[0].MemberIds.ToHashSet();

        game.AdvanceByHost();
        game.AdvanceByHost();
        game.AdvanceByHost();

        var pair2 = game.GetPublicSnapshot().Pairs[0].MemberIds.ToHashSet();
        Assert.Empty(pair1.Intersect(pair2));
    }

    [Fact]
    public void HeistCrew_StepAdvanceShouldChangePhaseCodeForTimerReset()
    {
        var (_, ids, names) = CreateReadyRoom(4);
        var game = new HeistCrewGame(ids, names, seed: 100);
        var snap1 = game.GetPublicSnapshot();
        foreach (var id in ids)
            game.SubmitAction(new ArcadeActionInput(id, "SUBMIT", Choice: "STAY"));
        var snap2 = game.GetPublicSnapshot();
        Assert.NotEqual(snap1.PhaseCode, snap2.PhaseCode);
    }

    [Fact]
    public void All12ArcadeMiniGames_ShouldAdvanceToCompletionAndProduceScores()
    {
        var (_, ids, names) = CreateReadyRoom(5);
        var minorityPrompts = new List<(string, string, string)>
        {
            ("Q1", "A", "B"), ("Q2", "A", "B"), ("Q3", "A", "B")
        };
        var courtCases = new List<string> { "Case 1", "Case 2" };

        IPartyArcadeGame[] games =
        [
            new SplitOrStealGame(ids, names, 1),
            new HotPotatoGame(ids, names, 2),
            new BlindAuctionGame(ids, names, 3),
            new SheriffAndSmugglerGame(ids, names, 4),
            new MinorityRuleGame(ids, names, minorityPrompts),
            new ChaosCourtGame(ids, names, courtCases, 5),
            new HeistCrewGame(ids, names, 6),
            new MexicanStandoffGame(ids, names),
            new PiratesSplitGame(ids, names, 7),
            new MysterySwapGame(ids, names, 8),
            new PoisonedChaliceGame(ids, names, 9),
            new OverloadedElevatorGame(ids, names)
        ];

        foreach (var game in games)
        {
            var safety = 0;
            while (!game.IsCompleted && safety++ < 30)
            {
                _ = game.GetPublicSnapshot();
                _ = game.GetPrivateSnapshot(ids[0]);
                game.ForceTimeoutAdvance();
            }

            Assert.True(game.IsCompleted, $"Game {game.Kind} did not complete.");
            var scores = game.GetFinalRawScores();
            Assert.Equal(ids.Count, scores.Count);
        }
    }
}
