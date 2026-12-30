using ChaosParty.Domain.Social;

namespace ChaosParty.Application.Matches;

public sealed record SocialAllianceDto(
    Guid AllianceId,
    string Name,
    IReadOnlyList<Guid> MemberIds,
    IReadOnlyList<string> MemberNames);

public sealed record SocialBetrayalDto(
    int RoundNumber,
    Guid BetrayerId,
    string BetrayerName,
    Guid TargetId,
    string TargetName,
    decimal RewardCp);

public sealed record ChaosVoteOptionDto(
    string Code,
    string Label);

public sealed record ChaosVoteStateDto(
    int RoundNumber,
    bool IsResolved,
    string? WinningOptionCode,
    string? WinningOptionLabel,
    IReadOnlyList<ChaosVoteOptionDto> Options,
    IReadOnlyCollection<Guid> VotedPlayerIds);

public sealed record SocialPublicMissionDto(
    Guid PlayerId,
    string DisplayName,
    string Title,
    decimal RewardCp,
    MissionStatus Status);

public sealed record SocialPublicStateDto(
    Guid MatchId,
    string RoomCode,
    int RoundNumber,
    bool IsEnabled,
    decimal MissionBonusCp,
    IReadOnlyList<SocialAllianceDto> Alliances,
    IReadOnlyList<SocialBetrayalDto> Betrayals,
    IReadOnlyList<SocialPublicMissionDto> PublicMissions,
    IReadOnlyCollection<Guid> ShieldedPlayerIds,
    IReadOnlyDictionary<Guid, int> UnusedCardCounts,
    ChaosVoteStateDto? ChaosVote,
    IReadOnlyList<string> EventLog,
    long StateVersion = 0);

public sealed record SocialRoleDto(
    int RoundNumber,
    TemporaryRoleType RoleType,
    string RoleName,
    string Description,
    bool IsAbilityUsed,
    bool IsExpired);

public sealed record SocialMissionDto(
    int RoundNumber,
    string Code,
    MissionType Type,
    string Title,
    decimal RewardCp,
    MissionStatus Status);

public sealed record SocialCardDto(
    Guid CardId,
    PowerCardType CardType,
    string CardName,
    string Description,
    int AcquiredRound,
    bool IsUsed,
    int? UsedInRound);

public sealed record SocialPrivateStateDto(
    Guid MatchId,
    Guid PlayerId,
    bool HasUsedBetrayalInMatch,
    bool HasUsedCardThisRound,
    bool IsJailed,
    SocialRoleDto? ActiveRole,
    SocialMissionDto? ActiveMission,
    IReadOnlyList<SocialCardDto> Cards,
    IReadOnlyList<string> PrivateInsights,
    long StateVersion = 0);