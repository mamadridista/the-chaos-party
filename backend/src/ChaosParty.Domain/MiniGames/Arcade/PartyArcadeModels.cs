namespace ChaosParty.Domain.MiniGames.Arcade;

public enum ArcadeGameKind
{
    SplitOrSteal = 4,
    HotPotato = 5,
    BlindAuction = 6,
    SheriffAndSmuggler = 7,
    MinorityRule = 8,
    ChaosCourt = 9,
    HeistCrew = 10,
    MexicanStandoff = 11,
    PiratesSplit = 12,
    MysterySwap = 13,
    PoisonedChalice = 14,
    OverloadedElevator = 15
}

public sealed record ArcadeActionInput(
    Guid PlayerId,
    string ActionType,
    string? Choice = null,
    Guid? TargetPlayerId = null,
    string? Text = null,
    int? Amount = null,
    IReadOnlyDictionary<Guid, int>? SplitMap = null);

public sealed record ArcadeChoiceOption(
    string Code,
    string Label,
    string? Description = null,
    string? Style = null);

public sealed record ArcadePairInfo(
    string GroupLabel,
    IReadOnlyList<Guid> MemberIds,
    string? Detail = null);

public sealed record ArcadePublicItem(
    string Id,
    string Title,
    string Subtitle,
    string? Badge = null,
    bool Highlighted = false);

public sealed record ArcadePublicSnapshot(
    ArcadeGameKind GameKind,
    string GameTitleFa,
    string GameSubtitleFa,
    string PhaseCode,
    string PhaseLabelFa,
    int SubRound,
    int TotalSubRounds,
    bool IsCompleted,
    bool CanHostAdvance,
    string? HostAdvanceLabelFa,
    string PromptTitle,
    string PromptBody,
    int? MeterValue,
    int? MeterMax,
    string? MeterLabel,
    IReadOnlyList<Guid> ActiveActorIds,
    IReadOnlyList<Guid> SubmittedPlayerIds,
    IReadOnlyList<ArcadeChoiceOption> PublicChoices,
    IReadOnlyList<ArcadePairInfo> Pairs,
    IReadOnlyList<ArcadePublicItem> PublicItems,
    IReadOnlyList<string> Highlights,
    IReadOnlyDictionary<Guid, decimal> Scores);

public sealed record ArcadePrivateSnapshot(
    Guid PlayerId,
    string? RoleInGameLabel,
    string? SecretTitle,
    string? SecretDetail,
    bool CanActNow,
    string? ActionPromptFa,
    string? InputMode,
    int? NumericMin,
    int? NumericMax,
    int? NumericBudget,
    IReadOnlyList<ArcadeChoiceOption> Choices,
    IReadOnlyList<Guid> ValidTargetPlayerIds,
    string? CurrentSubmissionLabel);

public interface IPartyArcadeGame
{
    ArcadeGameKind Kind { get; }
    bool IsCompleted { get; }
    (int? Seconds, string? Label) GetCurrentPhaseTimer();
    void SubmitAction(ArcadeActionInput input);
    void AdvanceByHost();
    void ForceTimeoutAdvance();
    void SetActivePlayers(IReadOnlyCollection<Guid> activePlayerIds);
    ArcadePublicSnapshot GetPublicSnapshot();
    ArcadePrivateSnapshot GetPrivateSnapshot(Guid playerId);
    IReadOnlyDictionary<Guid, decimal?> GetFinalRawScores();
}
