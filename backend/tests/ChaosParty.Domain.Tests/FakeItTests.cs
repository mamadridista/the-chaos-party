using ChaosParty.Domain.Exceptions;
using ChaosParty.Domain.MiniGames.FakeIt;

namespace ChaosParty.Domain.Tests;

public class FakeItTests
{
    private static List<FakeItPrompt> SamplePrompts() =>
    [
        new(Guid.NewGuid(), "کدام حیوان با زبانش گوشش را تمیز می‌کند؟", "زرافه", "Animals"),
        new(Guid.NewGuid(), "سس کچاپ در قرن ۱۹ به‌عنوان داروی چه چیزی فروخته می‌شد؟", "سوءهاضمه", "History")
    ];

    [Fact]
    public void SubmitFakeAnswer_MatchingRealAnswer_ShouldBeRejected()
    {
        var players = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToList();
        var game = FakeItGame.Create(players, SamplePrompts());
        game.StartFakeSubmission();

        Assert.Throws<DomainException>(() => game.SubmitFakeAnswer(players[0], "  زرافه "));
    }

    [Fact]
    public void DuplicateFakes_ShouldMergeIntoOneOption_AndRewardBothAuthors()
    {
        var players = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToList();
        var game = FakeItGame.Create(players, SamplePrompts());
        game.StartFakeSubmission();

        game.SubmitFakeAnswer(players[0], "گربه");
        game.SubmitFakeAnswer(players[1], " گربه "); // تکراری با فاصله
        game.SubmitFakeAnswer(players[2], "فیل");

        Assert.True(game.BuildOptionsAndStartVoting());
        Assert.Equal(3, game.CurrentOptions.Count); // 1 واقعی + 2 جعلی یکتا

        var mergedOption = game.CurrentOptions.First(o => o.DisplayText == "گربه");
        Assert.Equal(2, mergedOption.AuthorIds.Count);

        // بازیکن 3 به گزینه مشترک رأی می‌دهد؛ بازیکن 0 هم به گزینه خودش رأی می‌دهد (بدون پاداش فریب برای خودش)
        game.CastVote(players[3], mergedOption.OptionId);
        game.CastVote(players[0], mergedOption.OptionId);

        game.ResolveCurrentQuestion();

        // بازیکن 0 فقط از رأی بازیکن 3 امتیاز می‌گیرد (30)؛ بازیکن 1 از رأی 0 و 3 امتیاز می‌گیرد (60)
        Assert.Equal(30m, game.TotalFp[players[0]]);
        Assert.Equal(60m, game.TotalFp[players[1]]);
    }

    [Fact]
    public void BluffPoints_ShouldBeCappedAt60PerQuestion()
    {
        var players = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToList();
        var game = FakeItGame.Create(players, SamplePrompts());
        game.StartFakeSubmission();

        game.SubmitFakeAnswer(players[0], "فیل");
        game.SubmitFakeAnswer(players[1], "اسب");
        game.BuildOptionsAndStartVoting();

        var realOption = game.CurrentOptions.First(o => o.IsReal);
        var p0Fake = game.CurrentOptions.First(o => o.DisplayText == "فیل");

        game.CastVote(players[0], realOption.OptionId); // +100
        game.CastVote(players[1], p0Fake.OptionId);
        game.CastVote(players[2], p0Fake.OptionId);
        game.CastVote(players[3], p0Fake.OptionId); // ۳ رأی فریب -> سقف 60

        game.ResolveCurrentQuestion();

        Assert.Equal(160m, game.TotalFp[players[0]]);
    }
}