using ChaosParty.Domain.Exceptions;
using ChaosParty.Domain.MiniGames.FindTheSpy;

namespace ChaosParty.Domain.Tests;

public class FindTheSpyTests
{
    private static (FindTheSpyGame Game, List<Guid> Players, Guid SpyId) CreateGame(int count = 4)
    {
        var players = Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToList();
        var spyId = players[^1];
        var game = FindTheSpyGame.Create(players, spyId, "پیتزا", "غذا و نوشیدنی");
        return (game, players, spyId);
    }

    private static void CompleteAllThreeClueRounds(FindTheSpyGame game, List<Guid> players)
    {
        game.StartClueSubmission();
        for (var round = 1; round <= 3; round++)
        {
            foreach (var p in players)
            {
                game.SubmitClue(p, $"سرنخ {round}");
            }
        }
    }

    [Fact]
    public void PrivateInfo_SpyShouldNotReceiveSecretWord()
    {
        var (game, players, spyId) = CreateGame(4);

        var spyInfo = game.GetPrivateInfoFor(spyId);
        var citizenInfo = game.GetPrivateInfoFor(players[0]);

        Assert.True(spyInfo.IsSpy);
        Assert.Null(spyInfo.SecretWord);
        Assert.Equal("غذا و نوشیدنی", spyInfo.Category);

        Assert.False(citizenInfo.IsSpy);
        Assert.Equal("پیتزا", citizenInfo.SecretWord);
    }

    [Fact]
    public void SubmitClue_ContainingSecretWord_ShouldBeRejected()
    {
        var (game, players, _) = CreateGame(4);
        game.StartClueSubmission();

        Assert.Throws<DomainException>(() => game.SubmitClue(players[0], "پیتزا خوشمزه"));
    }

    [Fact]
    public void ClueSubmission_ThreeFullRounds_ShouldTransitionToDiscussionAndVoting()
    {
        var (game, players, _) = CreateGame(4);

        CompleteAllThreeClueRounds(game, players);

        Assert.Equal(FindTheSpyPhase.DiscussionAndVoting, game.Phase);
        Assert.Equal(12, game.Clues.Count);
    }

    [Fact]
    public void CastVote_SelfVote_ShouldBeRejected()
    {
        var (game, players, _) = CreateGame(4);
        CompleteAllThreeClueRounds(game, players);

        Assert.Throws<DomainException>(() => game.CastVote(players[0], players[0]));
    }

    [Fact]
    public void Voting_TieThenTieInRunoff_ShouldAwardSpyWin()
    {
        var (game, players, spyId) = CreateGame(4);
        CompleteAllThreeClueRounds(game, players);

        game.CastVote(players[0], spyId);
        game.CastVote(players[1], spyId);
        game.CastVote(players[2], players[0]);
        game.CastVote(spyId, players[0]);

        game.EnterVotePreparation();
        game.ResolveVoting();

        Assert.Equal(FindTheSpyPhase.RunoffVoting, game.Phase);
        Assert.Equal(2, game.RunoffCandidates.Count);

        // تساوی مجدد در Runoff
        game.CastVote(players[0], spyId);
        game.CastVote(players[1], spyId);
        game.CastVote(players[2], players[0]);
        game.CastVote(spyId, players[0]);

        game.ResolveVoting();

        Assert.Equal(FindTheSpyPhase.Completed, game.Phase);
        Assert.Equal(FindTheSpyOutcome.SpyWin, game.Outcome);
        Assert.Equal(100m, game.CpRewards[spyId]);
        Assert.Equal(20m, game.CpRewards[players[0]]);
    }

    [Fact]
    public void SpyCaught_AndGuessesWithPersianVariant_ShouldWin()
    {
        var (game, players, spyId) = CreateGame(4);
        CompleteAllThreeClueRounds(game, players);

        game.CastVote(players[0], spyId);
        game.CastVote(players[1], spyId);
        game.CastVote(players[2], spyId);

        game.EnterVotePreparation();
        game.ResolveVoting();

        Assert.Equal(FindTheSpyPhase.SpyGuess, game.Phase);

        // حدس با حرف عربی 'ي' و فاصله اضافه
        game.SubmitSpyGuess(spyId, "  پيتزا  ");

        Assert.Equal(FindTheSpyPhase.Completed, game.Phase);
        Assert.Equal(FindTheSpyOutcome.SpyWin, game.Outcome);
        Assert.Equal(100m, game.CpRewards[spyId]);
    }

    [Fact]
    public void SpyCaught_AndGuessesWrong_ShouldAwardCitizensWin()
    {
        var (game, players, spyId) = CreateGame(4);
        CompleteAllThreeClueRounds(game, players);

        game.CastVote(players[0], spyId);
        game.CastVote(players[1], spyId);
        game.CastVote(players[2], spyId);

        game.EnterVotePreparation();
        game.ResolveVoting();
        game.SubmitSpyGuess(spyId, "برگر");

        Assert.Equal(FindTheSpyPhase.Completed, game.Phase);
        Assert.Equal(FindTheSpyOutcome.CitizensWin, game.Outcome);
        Assert.Equal(20m, game.CpRewards[spyId]);
        Assert.Equal(100m, game.CpRewards[players[0]]);
    }
}