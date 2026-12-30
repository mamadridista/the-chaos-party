using ChaosParty.Domain.Enums;
using ChaosParty.Domain.Social;

namespace ChaosParty.Application.Matches;

public sealed record MatchPlayerScoreDto(
    Guid PlayerId,
    string DisplayName,
    string Status,
    decimal TotalCp,
    decimal LastRoundCp,
    decimal FinalRoundCp,
    int FirstPlaceCount,
    int CompletedMissionsCount,
    int Rank,
    bool HasCrown,
    bool IsHotTarget,
    string? RevealedCharacterKey);

public sealed record MatchOverviewDto(
    Guid MatchId,
    Guid RoomId,
    string RoomCode,
    Guid HostPlayerId,
    bool IsMultiRound,
    MatchStatus Status,
    int CurrentRoundNumber,
    int TotalRounds,
    RoundType CurrentRoundType,
    ActiveMiniGameType CurrentMiniGame,
    ShowTwistType CurrentTwist,
    string CurrentTwistLabel,
    bool HideScoresTemporarily,
    Guid? CrownHolderPlayerId,
    Guid? HotTargetPlayerId,
    GrandRevealPhase GrandRevealPhase,
    IReadOnlyList<ActiveMiniGameType> RoundSchedule,
    IReadOnlyList<MatchPlayerScoreDto> Leaderboard,
    IReadOnlyList<string> EventFeed,
    bool IsChatAllowed,
    string ChatChannel,
    string? ChatLabelFa,
    long StateVersion = 0);

public sealed record PhaseTimerDto(
    Guid MatchId,
    string RoomCode,
    bool IsEnabled,
    DateTimeOffset? DeadlineUtc,
    int? DurationSeconds,
    string? Label,
    DateTimeOffset ServerUtcNow,
    long StateVersion = 0);

public sealed record MatchReconnectSnapshotDto(
    MatchOverviewDto Overview,
    PhaseTimerDto Timer,
    FindTheSpyPublicStateDto? FindTheSpyPublic,
    FindTheSpyPrivateInfoDto? FindTheSpyPrivate,
    FakeItPublicStateDto? FakeItPublic,
    WhoWouldPublicStateDto? WhoWouldPublic,
    ArcadePublicStateDto? ArcadePublic,
    ArcadePrivateStateDto? ArcadePrivate,
    SocialPublicStateDto? SocialPublic,
    SocialPrivateStateDto? SocialPrivate,
    PermanentRolePrivateDto? RolePrivate,
    GrandRevealStateDto? GrandReveal,
    IReadOnlyList<ChatMessageDto> RecentChat);