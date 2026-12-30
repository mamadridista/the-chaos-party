using ChaosParty.Domain.MiniGames.WhoWould;

namespace ChaosParty.Domain.Tests;

public class WhoWouldTests
{
    private static List<WhoWouldPrompt> SamplePrompts() =>
    [
        new(Guid.NewGuid(), "چه کسی وسط سفر گم می‌شود؟", "Daily Life"),
        new(Guid.NewGuid(), "چه کسی بدون فکر تصمیم می‌گیرد؟", "Personality"),
        new(Guid.NewGuid(), "چه کسی در جزیره متروکه رهبر می‌شود؟", "Adventure")
    ];

    [Fact]
    public void SelfSelectionAndSpotlightBonus_ShouldAward130Wwp()
    {
        var players = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToList();
        var game = WhoWouldGame.Create(players, SamplePrompts());
        game.StartSelection();

        // همه از جمله خودش به players[2] رأی می‌دهند
        foreach (var p in players)
            game.SubmitSelection(p, players[2]);

        Assert.True(game.ResolveCurrentQuestion());

        Assert.Equal(130m, game.TotalWwp[players[2]]);
        Assert.Equal(100m, game.TotalWwp[players[0]]);
    }

    [Fact]
    public void TieForSpotlight_ShouldRewardAllTiedWinnersAndTheirVoters()
    {
        var players = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToList();
        var game = WhoWouldGame.Create(players, SamplePrompts());
        game.StartSelection();

        game.SubmitSelection(players[0], players[1]);
        game.SubmitSelection(players[1], players[1]);
        game.SubmitSelection(players[2], players[3]);
        game.SubmitSelection(players[3], players[3]);

        Assert.True(game.ResolveCurrentQuestion());

        var result = game.QuestionResults.First();
        Assert.Equal(2, result.SpotlightWinnerIds.Count);
        Assert.Equal(130m, game.TotalWwp[players[1]]);
        Assert.Equal(130m, game.TotalWwp[players[3]]);
        Assert.Equal(100m, game.TotalWwp[players[0]]);
        Assert.Equal(100m, game.TotalWwp[players[2]]);
    }

    [Fact]
    public void FullThreeQuestions_ShouldCompleteAndConvertWwpToCp()
    {
        var players = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToList();
        var game = WhoWouldGame.Create(players, SamplePrompts());

        for (var q = 0; q < 3; q++)
        {
            game.StartSelection();
            game.SubmitSelection(players[0], players[0]);
            game.SubmitSelection(players[1], players[0]);
            game.SubmitSelection(players[2], players[0]);
            game.SubmitSelection(players[3], players[1]);

            Assert.True(game.ResolveCurrentQuestion());
            game.AdvanceToNextQuestionOrComplete();
        }

        Assert.Equal(WhoWouldPhase.Completed, game.Phase);
        Assert.Equal(390m, game.TotalWwp[players[0]]);
        Assert.Equal(100m, game.FinalCp[players[0]]);
    }
}