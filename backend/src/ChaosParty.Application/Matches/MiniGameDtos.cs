using ChaosParty.Domain.MiniGames.Arcade;
using ChaosParty.Domain.MiniGames.FakeIt;
using ChaosParty.Domain.MiniGames.WhoWould;
using ChaosParty.Domain.Social;

namespace ChaosParty.Application.Matches;

public enum ActiveMiniGameType
{
    FindTheSpy = 1,
    FakeIt = 2,
    WhoWould = 3,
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

public sealed record FakeItOptionDto(
    Guid OptionId,
    string DisplayText,
    bool? IsReal,
    IReadOnlyCollection<Guid> AuthorIds,
    int? VoteCount);

public sealed record FakeItPublicStateDto(
    Guid MatchId,
    string RoomCode,
    FakeItPhase Phase,
    int CurrentQuestionIndex,
    int TotalQuestions,
    string Category,
    string QuestionText,
    string? RevealedCorrectAnswer,
    string? Notice,
    IReadOnlyList<MatchPlayerInfoDto> Players,
    IReadOnlyCollection<Guid> SubmittedPlayerIds,
    IReadOnlyCollection<Guid> VotedPlayerIds,
    IReadOnlyList<FakeItOptionDto> Options,
    IReadOnlyDictionary<Guid, decimal> TotalFp,
    IReadOnlyDictionary<Guid, decimal> FinalCp,
    long StateVersion = 0);

public sealed record WhoWouldQuestionResultDto(
    int QuestionIndex,
    string QuestionText,
    IReadOnlyDictionary<Guid, int> VoteCounts,
    IReadOnlyCollection<Guid> SpotlightWinnerIds);

public sealed record WhoWouldPublicStateDto(
    Guid MatchId,
    string RoomCode,
    WhoWouldPhase Phase,
    int CurrentQuestionIndex,
    int TotalQuestions,
    string Category,
    string QuestionText,
    IReadOnlyList<MatchPlayerInfoDto> Players,
    IReadOnlyCollection<Guid> VotedPlayerIds,
    IReadOnlyList<WhoWouldQuestionResultDto> QuestionResults,
    IReadOnlyDictionary<Guid, decimal> TotalWwp,
    IReadOnlyDictionary<Guid, decimal> FinalCp,
    long StateVersion = 0);

public sealed record ArcadePublicStateDto(
    Guid MatchId,
    string RoomCode,
    IReadOnlyList<MatchPlayerInfoDto> Players,
    ArcadePublicSnapshot State,
    long StateVersion = 0);

public sealed record ArcadePrivateStateDto(
    Guid MatchId,
    Guid PlayerId,
    ArcadePrivateSnapshot State,
    long StateVersion = 0);

public sealed record PermanentRolePrivateDto(
    Guid MatchId,
    Guid PlayerId,
    PermanentCharacterRole Role,
    string CharacterKey,
    string CharacterNameFa,
    string RoleTitleFa,
    string PowerCode,
    string PowerNameFa,
    string PowerDescriptionFa,
    string PassiveNameFa,
    string PassiveDescriptionFa,
    int UsesRemaining,
    int MaxUses,
    bool CanUseThisRound,
    bool RequiresTarget,
    bool CanTargetSelf,
    PermanentMissionType MissionType,
    string MissionTitleFa,
    string MissionDescriptionFa,
    decimal MissionRewardCp,
    string? NextMiniGamePreviewFa,
    bool IsPartyFeverActive,
    IReadOnlyList<string> PrivateIntel,
    IReadOnlyDictionary<Guid, PermanentCharacterRole> KnownRoles,
    long StateVersion = 0);

public sealed record GrandRevealPlayerResultDto(
    Guid PlayerId,
    string DisplayName,
    PermanentCharacterRole Role,
    string CharacterKey,
    string CharacterNameFa,
    string RoleTitleFa,
    string MissionTitleFa,
    string MissionDescriptionFa,
    bool MissionSucceeded,
    decimal MissionBonusCp,
    string MissionNote,
    int CorrectRoleGuesses,
    decimal RoleGuessBonusCp,
    decimal ExtraRoleBonusCp,
    decimal FinalTotalCp,
    int FinalRank);

public sealed record GrandRevealStateDto(
    Guid MatchId,
    string RoomCode,
    GrandRevealPhase Phase,
    IReadOnlyCollection<Guid> SubmittedGuessPlayerIds,
    IReadOnlyList<GrandRevealPlayerResultDto> Results,
    long StateVersion = 0);

public sealed record LiveTauntDto(
    Guid MatchId,
    string RoomCode,
    Guid PlayerId,
    string DisplayName,
    string CharacterKey,
    string Message,
    DateTimeOffset SentAtUtc);

public sealed record ChatMessageDto(
    Guid MessageId,
    Guid MatchId,
    string RoomCode,
    string Channel,
    Guid SenderId,
    string SenderName,
    string Text,
    DateTimeOffset SentAtUtc);