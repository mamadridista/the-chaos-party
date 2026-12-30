namespace ChaosParty.Domain.MiniGames.WhoWould;

public enum WhoWouldPhase
{
    QuestionReveal = 1,
    Selection = 2,
    QuestionResult = 3,
    Completed = 4
}

public sealed record WhoWouldPrompt(
    Guid PromptId,
    string QuestionText,
    string Category);

/// <summary>
/// خروجی عمومی نتیجه سؤال: فقط تعداد رأی هر نفر (هویت رأی‌دهندگان هرگز افشا نمی‌شود).
/// </summary>
public sealed record WhoWouldQuestionResult(
    int QuestionIndex,
    IReadOnlyDictionary<Guid, int> VoteCounts,
    IReadOnlyCollection<Guid> SpotlightWinnerIds);