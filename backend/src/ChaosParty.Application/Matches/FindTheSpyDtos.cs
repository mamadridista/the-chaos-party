using ChaosParty.Domain.MiniGames.FindTheSpy;

namespace ChaosParty.Application.Matches;

public sealed record MatchPlayerInfoDto(
    Guid PlayerId,
    string DisplayName);

public sealed record FindTheSpyPrivateInfoDto(
    Guid MatchId,
    Guid PlayerId,
    bool IsSpy,
    string Category,
    string? SecretWord);

public sealed record FindTheSpyPublicStateDto(
    Guid MatchId,
    string RoomCode,
    FindTheSpyPhase Phase,
    FindTheSpyOutcome Outcome,
    string Category,
    int CurrentClueRound,
    Guid? CurrentTurnPlayerId,
    IReadOnlyList<MatchPlayerInfoDto> Players,
    IReadOnlyCollection<FindTheSpyClue> Clues,
    IReadOnlyCollection<Guid> RunoffCandidates,
    Guid? AccusedPlayerId,
    string? SpyGuessText,
    Guid? RevealedSpyPlayerId,
    string? RevealedSecretWord,
    IReadOnlyDictionary<Guid, decimal> CpRewards,
    long StateVersion = 0);