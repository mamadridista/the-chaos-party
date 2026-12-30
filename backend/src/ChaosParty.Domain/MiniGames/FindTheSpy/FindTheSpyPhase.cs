namespace ChaosParty.Domain.MiniGames.FindTheSpy;

public enum FindTheSpyPhase
{
    RoleReveal = 1,
    ClueSubmission = 2,
    DiscussionAndVoting = 3,
    VotePreparation = 4,
    RunoffVoting = 5,
    SpyGuess = 6,
    Completed = 7
}

public enum FindTheSpyOutcome
{
    None = 0,
    CitizensWin = 1,
    SpyWin = 2
}