using ChaosParty.Domain.Exceptions;
using ChaosParty.Domain.MiniGames.Arcade;

namespace ChaosParty.Domain.Tests;

public class AuditRegressionTests
{
    private static (List<Guid> Ids, Dictionary<Guid, string> Names) CreatePlayers(int count = 4)
    {
        var ids = new List<Guid>();
        var names = new Dictionary<Guid, string>();
        for (var i = 1; i <= count; i++)
        {
            var id = Guid.NewGuid();
            ids.Add(id);
            names[id] = $"P{i}";
        }
        return (ids, names);
    }

    [Fact]
    public void SplitOrSteal_ThreePlayerTableAllSplit_UsesGroupWordInsteadOfBoth()
    {
        var (ids, names) = CreatePlayers(5);
        var game = new SplitOrStealGame(ids, names, seed: 12);

        foreach (var id in ids)
            game.SubmitAction(new ArcadeActionInput(id, "SUBMIT", Choice: "SPLIT"));

        var snap = game.GetPublicSnapshot();
        Assert.Equal("REVEAL", snap.PhaseCode);
        Assert.Contains(snap.Highlights, h => h.Contains("همه به هم اعتماد کردند"));
    }

    [Fact]
    public void BlindAuction_NullNegativeOrOverBudgetBid_ShouldThrow()
    {
        var (ids, names) = CreatePlayers(4);
        var game = new BlindAuctionGame(ids, names, seed: 7);

        Assert.Throws<DomainException>(() => game.SubmitAction(new ArcadeActionInput(ids[0], "SUBMIT", Amount: null)));
        Assert.Throws<DomainException>(() => game.SubmitAction(new ArcadeActionInput(ids[0], "SUBMIT", Amount: -1)));
        Assert.Throws<DomainException>(() => game.SubmitAction(new ArcadeActionInput(ids[0], "SUBMIT", Amount: 101)));
    }

    [Fact]
    public void SheriffAndSmuggler_InvalidInspectTarget_ShouldThrow()
    {
        var (ids, names) = CreatePlayers(4);
        var game = new SheriffAndSmugglerGame(ids, names, seed: 9);
        game.AdvanceByHost(); // PACK -> INSPECT
        var sheriffId = game.GetPublicSnapshot().ActiveActorIds[0];

        Assert.Throws<DomainException>(() =>
            game.SubmitAction(new ArcadeActionInput(sheriffId, "SUBMIT", TargetPlayerId: Guid.NewGuid())));
    }

    [Fact]
    public void SheriffAndSmuggler_SheriffDisconnectedWhenMerchantsFinish_ShouldResolveTurn()
    {
        var (ids, names) = CreatePlayers(4);
        var game = new SheriffAndSmugglerGame(ids, names, seed: 9);
        var merchants = game.GetPublicSnapshot().ActiveActorIds.ToList();
        game.SetActivePlayers(merchants); // sheriff disconnected

        foreach (var merchantId in merchants)
            game.SubmitAction(new ArcadeActionInput(merchantId, "SUBMIT", Choice: "HONEST"));

        Assert.Equal("REVEAL", game.GetPublicSnapshot().PhaseCode);
    }

    [Fact]
    public void MinorityRule_EmptyPrompts_ShouldThrow()
    {
        var (ids, names) = CreatePlayers(4);
        Assert.Throws<DomainException>(() => new MinorityRuleGame(ids, names, []));
    }

    [Fact]
    public void MinorityRule_ZeroVotes_ShouldNotAwardPoints()
    {
        var (ids, names) = CreatePlayers(4);
        var game = new MinorityRuleGame(ids, names, [("Q1", "A", "B")]);

        game.AdvanceByHost(); // VOTE -> REVEAL with 0 votes
        var snap = game.GetPublicSnapshot();
        Assert.Equal("REVEAL", snap.PhaseCode);
        Assert.All(snap.Scores.Values, score => Assert.Equal(0m, score));
    }

    [Fact]
    public void ChaosCourt_EmptyCases_ShouldThrow()
    {
        var (ids, names) = CreatePlayers(4);
        Assert.Throws<DomainException>(() => new ChaosCourtGame(ids, names, [], seed: 1));
    }

    [Fact]
    public void ChaosCourt_ZeroJuryVotes_ShouldNotAwardFreePoints()
    {
        var (ids, names) = CreatePlayers(4);
        var game = new ChaosCourtGame(ids, names, ["Case 1"], seed: 1);

        game.AdvanceByHost(); // DEFENSE -> JURY_VOTE
        game.AdvanceByHost(); // JURY_VOTE -> VERDICT with 0 votes

        var snap = game.GetPublicSnapshot();
        Assert.Equal("VERDICT", snap.PhaseCode);
        Assert.All(snap.Scores.Values, score => Assert.Equal(0m, score));
    }

    [Fact]
    public void ChaosCourt_AllJuryDisconnect_ShouldResolveVerdict()
    {
        var (ids, names) = CreatePlayers(4);
        var game = new ChaosCourtGame(ids, names, ["Case 1"], seed: 3);
        var defendants = game.GetPublicSnapshot().ActiveActorIds.ToList();

        game.AdvanceByHost(); // DEFENSE -> JURY_VOTE
        game.SetActivePlayers(defendants); // jury disconnected

        Assert.Equal("VERDICT", game.GetPublicSnapshot().PhaseCode);
    }

    [Fact]
    public void PiratesSplit_InvalidPlayerInSplitMap_ShouldThrow()
    {
        var (ids, names) = CreatePlayers(4);
        var game = new PiratesSplitGame(ids, names, seed: 11);
        var captainId = game.GetPublicSnapshot().ActiveActorIds[0];

        var badSplit = ids.ToDictionary(id => id, _ => 25);
        badSplit[Guid.NewGuid()] = 0;

        var ex = Assert.Throws<DomainException>(() =>
            game.SubmitAction(new ArcadeActionInput(captainId, "SUBMIT", SplitMap: badSplit)));
        Assert.Contains("نامعتبر", ex.Message);
    }

    [Fact]
    public void PiratesSplit_AllCrewDisconnectInVote_ShouldResolveMutiny()
    {
        var (ids, names) = CreatePlayers(4);
        var game = new PiratesSplitGame(ids, names, seed: 11);
        var captainId = game.GetPublicSnapshot().ActiveActorIds[0];

        game.AdvanceByHost(); // PROPOSE -> VOTE
        game.SetActivePlayers([captainId]); // all crew disconnected

        Assert.Equal("RESULT", game.GetPublicSnapshot().PhaseCode);
    }

    [Fact]
    public void MysterySwap_AdvanceByHost_ShouldSkipDisconnectedTurn()
    {
        var (ids, names) = CreatePlayers(4);
        var game = new MysterySwapGame(ids, names, seed: 5);
        var first = game.GetPublicSnapshot().ActiveActorIds[0];
        var onlineOther = ids.First(id => id != first);

        game.SetActivePlayers([first, onlineOther]);
        game.AdvanceByHost();

        var snap = game.GetPublicSnapshot();
        Assert.True(snap.PhaseCode == "REVEAL" || snap.ActiveActorIds[0] == onlineOther);
    }

    [Fact]
    public void PoisonedChalice_EmptyActivePlayers_ShouldNotAdvancePhase()
    {
        var (ids, names) = CreatePlayers(4);
        var game = new PoisonedChaliceGame(ids, names, seed: 8);

        game.SetActivePlayers([]);
        Assert.Equal("POISON", game.GetPublicSnapshot().PhaseCode);
    }
}