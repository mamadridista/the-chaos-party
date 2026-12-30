namespace ChaosParty.Domain.MiniGames.FindTheSpy;

public sealed record FindTheSpyClue(
    int ClueRound,
    Guid PlayerId,
    string? Text,
    bool IsNoResponse);