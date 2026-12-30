using System.Collections.Concurrent;
using System.Text.Json;
using ChaosParty.Domain.Entities;
using ChaosParty.Domain.Enums;
using ChaosParty.Domain.MiniGames.Arcade;
using ChaosParty.Domain.MiniGames.FakeIt;
using ChaosParty.Domain.MiniGames.FindTheSpy;
using ChaosParty.Domain.MiniGames.WhoWould;
using ChaosParty.Domain.Social;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ChaosParty.Application.Matches;

public sealed class ActiveMatchSession
{
    public object SyncRoot { get; } = new();
    public Guid MatchId => Match.Id;
    public Guid RoomId { get; }
    public string RoomCode { get; }
    public Guid HostPlayerId { get; set; }
    public bool IsMultiRound { get; }
    public List<ActiveMiniGameType> RoundSchedule { get; }
    public ActiveMiniGameType ActiveMiniGame { get; set; }
    public Match Match { get; }
    public IReadOnlyDictionary<Guid, string> PlayerNames { get; }
    public IReadOnlyList<Guid> PlayerOrder { get; }
    public int LastSettledRoundNumber { get; set; }

    public bool AutoTimersEnabled { get; set; } = true;
    public DateTimeOffset? PhaseDeadlineUtc { get; set; }
    public int? PhaseDurationSeconds { get; set; }
    public string? PhaseTimerLabel { get; set; }
    public TimeSpan? RemainingTimeWhenPaused { get; set; }
    public int PhaseTimerVersion { get; set; }
    public int PhaseExtensionCount { get; set; }

    public Dictionary<Guid, DateTimeOffset> LastReconnectUtc { get; } = [];
    public Dictionary<Guid, DateTimeOffset> PendingDisconnectDeadlines { get; } = [];
    public Dictionary<Guid, DateTimeOffset> LastChatUtc { get; } = [];
    public Dictionary<Guid, DateTimeOffset> LastTauntUtc { get; } = [];

    private DateTimeOffset _lastUpdatedUtc = DateTimeOffset.UtcNow;
    public long StateVersion { get; private set; } = 1;
    public DateTimeOffset LastUpdatedUtc
    {
        get => _lastUpdatedUtc;
        set
        {
            _lastUpdatedUtc = value;
            StateVersion++;
        }
    }

    public long BumpStateVersion() => ++StateVersion;

    public DateTimeOffset? CompletedAtUtc { get; set; }
    public bool RoomMarkedCompleted { get; set; }

    public FindTheSpyGame? FindTheSpy { get; set; }
    public FakeItGame? FakeIt { get; set; }
    public WhoWouldGame? WhoWould { get; set; }
    public IPartyArcadeGame? ArcadeGame { get; set; }

    public HashSet<Guid> FakeItSubmittedPlayerIds { get; } = [];
    public HashSet<Guid> FakeItVotedPlayerIds { get; } = [];
    public Dictionary<Guid, Guid> FakeItCurrentVotes { get; } = [];
    public Dictionary<int, List<Guid>> FakeItOptionOrders { get; } = [];
    public HashSet<Guid> UsedFakeItPromptIds { get; } = [];
    public string? FakeItNotice { get; set; }

    public HashSet<Guid> WhoWouldVotedPlayerIds { get; } = [];
    public List<string> WhoWouldQuestionTexts { get; } = [];
    public HashSet<Guid> UsedWhoWouldPromptIds { get; } = [];

    public Dictionary<Guid, AssignedPermanentRole> PermanentRoles { get; } = [];
    public Dictionary<Guid, AssignedPermanentMission> PermanentMissions { get; } = [];

    public ShowTwistType CurrentTwist { get; set; } = ShowTwistType.Normal;
    public Guid? RoundStartCrownHolderId { get; set; }
    public HashSet<Guid> RoundStartBottomHalfIds { get; } = [];

    public Dictionary<Guid, Guid> RoundShieldByGuardian { get; } = [];
    public Dictionary<Guid, Guid> RoundFoxSwapTarget { get; } = [];
    public Dictionary<Guid, Guid> RoundGamblerBet { get; } = [];
    public HashSet<Guid> RoundPickpocketUsers { get; } = [];
    public HashSet<Guid> RoundRoyalDecreeUsers { get; } = [];
    public Dictionary<Guid, Guid> RoundPartyLinks { get; } = [];
    public Guid? RoundHotTargetPlayerId { get; set; }
    public Guid? RoundHotTargetLlamaId { get; set; }

    public Dictionary<Guid, Guid> PendingNextRoundShieldByGuardian { get; } = [];
    public Dictionary<Guid, Guid> PendingNextRoundFoxSwapTarget { get; } = [];
    public Dictionary<Guid, Guid> PendingNextRoundGamblerBet { get; } = [];
    public HashSet<Guid> PendingNextRoundPickpocketUsers { get; } = [];
    public Dictionary<Guid, Guid> PendingNextRoundPartyLinks { get; } = [];
    public Guid? PendingNextRoundHotTargetPlayerId { get; set; }
    public Guid? PendingNextRoundHotTargetLlamaId { get; set; }

    public Dictionary<Guid, Guid?> RoundStealCardTargets { get; } = [];
    public HashSet<Guid> RoundVoteSwapBoostPlayers { get; } = [];

    public Dictionary<Guid, List<int>> PlayerRoundRanks { get; } = [];
    public Dictionary<Guid, int> HostileTargetedCounts { get; } = [];
    public Dictionary<Guid, int> GamblerCorrectStreak { get; } = [];
    public Dictionary<Guid, int> PartyMonkeyTopHalfStreak { get; } = [];
    public HashSet<Guid> PartyMonkeyFeverNextRound { get; } = [];
    public Dictionary<Guid, Dictionary<Guid, PermanentCharacterRole>> PlayerKnownRoles { get; } = [];
    public Dictionary<Guid, List<string>> RolePrivateIntel { get; } = [];
    public List<string> MatchEventFeed { get; } = [];
    public List<ChatMessageDto> RoomChatMessages { get; } = [];
    public Dictionary<string, List<ChatMessageDto>> ScopedChatMessages { get; } = [];

    public GrandRevealPhase GrandRevealPhase { get; set; } = GrandRevealPhase.NotStarted;
    public Dictionary<Guid, Dictionary<Guid, PermanentCharacterRole>> RoleGuesses { get; } = [];
    public List<GrandRevealPlayerResultDto> GrandRevealResults { get; } = [];

    public SocialMatchEngine Social { get; } = new();
    public ChaosVoteSession? CurrentChaosVote { get; set; }
    public HashSet<Guid> ChaosVotedPlayerIds { get; } = [];
    public HashSet<Guid> ShieldedPlayerIds { get; } = [];
    public decimal ChaosMissionBonusCp { get; set; }
    public decimal NextRoundMissionBonusCp { get; set; }
    public bool UnderdogDoubleActiveThisRound { get; set; }
    public bool UnderdogDoubleNextRound { get; set; }
    public Dictionary<string, string> MissionTitlesByCode { get; } = [];
    public Dictionary<Guid, List<string>> PrivateInsights { get; } = [];
    public List<string> SocialEventLog { get; } = [];

    public ActiveMatchSession(
        Guid roomId,
        string roomCode,
        Guid hostPlayerId,
        bool isMultiRound,
        bool autoTimersEnabled,
        IEnumerable<ActiveMiniGameType> roundSchedule,
        ActiveMiniGameType activeMiniGame,
        Match match,
        IReadOnlyDictionary<Guid, string> playerNames,
        IReadOnlyList<Guid> playerOrder)
    {
        RoomId = roomId;
        RoomCode = roomCode;
        HostPlayerId = hostPlayerId;
        IsMultiRound = isMultiRound;
        AutoTimersEnabled = autoTimersEnabled;
        RoundSchedule = roundSchedule.ToList();
        ActiveMiniGame = activeMiniGame;
        Match = match;
        PlayerNames = playerNames;
        PlayerOrder = playerOrder;

        foreach (var pid in playerOrder)
        {
            PlayerRoundRanks[pid] = [];
            HostileTargetedCounts[pid] = 0;
            GamblerCorrectStreak[pid] = 0;
            PartyMonkeyTopHalfStreak[pid] = 0;
            PlayerKnownRoles[pid] = [];
            RolePrivateIntel[pid] = [];
        }
    }

    public void ResetMiniGameHelpers()
    {
        FakeItSubmittedPlayerIds.Clear();
        FakeItVotedPlayerIds.Clear();
        FakeItCurrentVotes.Clear();
        FakeItOptionOrders.Clear();
        FakeItNotice = null;
        WhoWouldVotedPlayerIds.Clear();
        WhoWouldQuestionTexts.Clear();
    }

    public void ResetAndPromotePerRoundRoleEffects()
    {
        RoundShieldByGuardian.Clear();
        RoundFoxSwapTarget.Clear();
        RoundGamblerBet.Clear();
        RoundPickpocketUsers.Clear();
        RoundRoyalDecreeUsers.Clear();
        RoundPartyLinks.Clear();
        RoundStealCardTargets.Clear();
        RoundVoteSwapBoostPlayers.Clear();
        RoundHotTargetPlayerId = null;
        RoundHotTargetLlamaId = null;

        foreach (var kv in PendingNextRoundShieldByGuardian) RoundShieldByGuardian[kv.Key] = kv.Value;
        foreach (var kv in PendingNextRoundFoxSwapTarget) RoundFoxSwapTarget[kv.Key] = kv.Value;
        foreach (var kv in PendingNextRoundGamblerBet) RoundGamblerBet[kv.Key] = kv.Value;
        foreach (var id in PendingNextRoundPickpocketUsers) RoundPickpocketUsers.Add(id);
        foreach (var kv in PendingNextRoundPartyLinks) RoundPartyLinks[kv.Key] = kv.Value;
        RoundHotTargetPlayerId = PendingNextRoundHotTargetPlayerId;
        RoundHotTargetLlamaId = PendingNextRoundHotTargetLlamaId;

        PendingNextRoundShieldByGuardian.Clear();
        PendingNextRoundFoxSwapTarget.Clear();
        PendingNextRoundGamblerBet.Clear();
        PendingNextRoundPickpocketUsers.Clear();
        PendingNextRoundPartyLinks.Clear();
        PendingNextRoundHotTargetPlayerId = null;
        PendingNextRoundHotTargetLlamaId = null;
    }
}

public sealed record CompletedMatchRecord(
    Guid MatchId,
    Guid RoomId,
    string RoomCode,
    int TotalRounds,
    DateTimeOffset CompletedAtUtc,
    IReadOnlyList<MatchPlayerScoreDto> FinalLeaderboard);

public sealed class MatchSessionStore
{
    private readonly ConcurrentDictionary<Guid, ActiveMatchSession> _sessions = new();
    private readonly object _historyLock = new();
    private readonly string? _historyFilePath;
    private readonly ILogger<MatchSessionStore> _logger;

    public MatchSessionStore(string? historyFilePath = null, ILogger<MatchSessionStore>? logger = null)
    {
        _historyFilePath = historyFilePath;
        _logger = logger ?? NullLogger<MatchSessionStore>.Instance;
    }

    public void Add(ActiveMatchSession session) => _sessions[session.MatchId] = session;
    public ActiveMatchSession? Get(Guid matchId) => _sessions.TryGetValue(matchId, out var session) ? session : null;
    public IReadOnlyCollection<ActiveMatchSession> GetAll() => _sessions.Values.ToList();

    public ActiveMatchSession? FindLatestActiveForPlayer(Guid playerId) =>
        _sessions.Values
            .Where(s =>
                s.PlayerNames.ContainsKey(playerId) &&
                (s.Match.Status is not (MatchStatus.Completed or MatchStatus.Cancelled) ||
                 s.GrandRevealPhase == GrandRevealPhase.RoleGuessing))
            .OrderByDescending(s => s.LastUpdatedUtc)
            .FirstOrDefault();

    public ActiveMatchSession? FindActiveByRoomCodeForPlayer(string roomCode, Guid playerId)
    {
        var normalized = roomCode.Trim().ToUpperInvariant();
        return _sessions.Values
            .Where(s =>
                string.Equals(s.RoomCode, normalized, StringComparison.OrdinalIgnoreCase) &&
                s.PlayerNames.ContainsKey(playerId) &&
                (s.Match.Status is not (MatchStatus.Completed or MatchStatus.Cancelled) ||
                 s.GrandRevealPhase == GrandRevealPhase.RoleGuessing))
            .OrderByDescending(s => s.LastUpdatedUtc)
            .FirstOrDefault();
    }

    public bool IsPlayerMemberOfRoomCode(string roomCode, Guid playerId)
    {
        var normalized = roomCode.Trim().ToUpperInvariant();
        return _sessions.Values.Any(s =>
            string.Equals(s.RoomCode, normalized, StringComparison.OrdinalIgnoreCase) &&
            s.PlayerNames.ContainsKey(playerId));
    }

    public IReadOnlyList<Guid> PurgeExpiredSessions(TimeSpan completedTtl, TimeSpan idleTtl)
    {
        var now = DateTimeOffset.UtcNow;
        var purgedRoomIds = new List<Guid>();

        foreach (var session in _sessions.Values.ToList())
        {
            bool shouldRemove;
            bool needsRoomClose;
            lock (session.SyncRoot)
            {
                var isDone = session.Match.Status is MatchStatus.Completed or MatchStatus.Cancelled &&
                             session.GrandRevealPhase != GrandRevealPhase.RoleGuessing;
                shouldRemove = isDone
                    ? (now - (session.CompletedAtUtc ?? session.LastUpdatedUtc)) > completedTtl
                    : (now - session.LastUpdatedUtc) > idleTtl;
                needsRoomClose = shouldRemove && !session.RoomMarkedCompleted;
            }

            if (shouldRemove && _sessions.TryRemove(session.MatchId, out _) && needsRoomClose)
                purgedRoomIds.Add(session.RoomId);
        }
        return purgedRoomIds;
    }

    public bool SaveCompletedSummary(CompletedMatchRecord record)
    {
        if (string.IsNullOrWhiteSpace(_historyFilePath)) return false;
        lock (_historyLock)
        {
            try
            {
                var dir = Path.GetDirectoryName(_historyFilePath);
                if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);

                List<CompletedMatchRecord> existing = [];
                if (File.Exists(_historyFilePath))
                {
                    existing = JsonSerializer.Deserialize<List<CompletedMatchRecord>>(File.ReadAllText(_historyFilePath)) ?? [];
                }

                if (existing.Any(r => r.MatchId == record.MatchId)) return true;
                existing.Insert(0, record);
                if (existing.Count > 200) existing.RemoveRange(200, existing.Count - 200);

                var tmpPath = $"{_historyFilePath}.{Guid.NewGuid():N}.tmp";
                File.WriteAllText(tmpPath, JsonSerializer.Serialize(existing));
                File.Move(tmpPath, _historyFilePath, overwrite: true);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to persist completed match summary for MatchId={MatchId} at {Path}.",
                    record.MatchId, _historyFilePath);
                return false;
            }
        }
    }
}