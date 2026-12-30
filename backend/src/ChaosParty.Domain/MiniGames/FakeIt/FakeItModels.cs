namespace ChaosParty.Domain.MiniGames.FakeIt;

public enum FakeItPhase
{
    QuestionReveal = 1,
    FakeSubmission = 2,
    Voting = 3,
    QuestionResult = 4,
    Completed = 5
}

public sealed record FakeItPrompt(
    Guid PromptId,
    string QuestionText,
    string CorrectAnswer,
    string Category);

public sealed record FakeItOption(
    Guid OptionId,
    string DisplayText,
    bool IsReal,
    IReadOnlyCollection<Guid> AuthorIds);