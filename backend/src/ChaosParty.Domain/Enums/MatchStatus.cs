namespace ChaosParty.Domain.Enums;

public enum MatchStatus
{
    Starting = 1,
    RoundActive = 2,
    RoundResolving = 3,
    RoundResults = 4,
    FinalActive = 5,
    FinalResolving = 6,
    Completed = 7,
    Paused = 8,
    Cancelled = 9
}