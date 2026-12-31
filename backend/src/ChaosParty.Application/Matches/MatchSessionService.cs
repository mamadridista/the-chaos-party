using ChaosParty.Application.Realtime;
using ChaosParty.Application.Rooms;
using ChaosParty.Domain.Entities;
using ChaosParty.Domain.Enums;
using ChaosParty.Domain.Exceptions;
using ChaosParty.Domain.MiniGames.Arcade;
using ChaosParty.Domain.MiniGames.FakeIt;
using ChaosParty.Domain.MiniGames.FindTheSpy;
using ChaosParty.Domain.MiniGames.WhoWould;
using ChaosParty.Domain.Social;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ChaosParty.Application.Matches;

public sealed partial class MatchSessionService
{
    private const decimal RoleAbilityBonusCp = 15m;
    private const decimal CardStealAmountCp = 15m;
    private const decimal CardVoteSwapBonusCp = 15m;
    private const decimal ChaosCatchupBonusCp = 15m;
    private const decimal ChaosRandomBonusCp = 20m;
    private const decimal ChaosMissionBoostAmount = 15m;
    private const int MaxPhaseExtensions = 2;
    public static readonly TimeSpan DisconnectGracePeriod = TimeSpan.FromSeconds(20);

    private static readonly ActiveMiniGameType[] AllFifteenMiniGames =
    [
        ActiveMiniGameType.FindTheSpy,
        ActiveMiniGameType.FakeIt,
        ActiveMiniGameType.WhoWould,
        ActiveMiniGameType.SplitOrSteal,
        ActiveMiniGameType.HotPotato,
        ActiveMiniGameType.BlindAuction,
        ActiveMiniGameType.SheriffAndSmuggler,
        ActiveMiniGameType.MinorityRule,
        ActiveMiniGameType.ChaosCourt,
        ActiveMiniGameType.HeistCrew,
        ActiveMiniGameType.MexicanStandoff,
        ActiveMiniGameType.PiratesSplit,
        ActiveMiniGameType.MysterySwap,
        ActiveMiniGameType.PoisonedChalice,
        ActiveMiniGameType.OverloadedElevator
    ];

    private static readonly PowerCardType[] AllCardTypes =
    [
        PowerCardType.Shield,
        PowerCardType.VoteSwap,
        PowerCardType.SpyGlass,
        PowerCardType.Steal
    ];

    private readonly IRoomRepository _roomRepository;
    private readonly MatchSessionStore _store;
    private readonly IGameNotifier _notifier;
    private readonly GameContentProvider _content;
    private readonly ILogger<MatchSessionService> _logger;

    public MatchSessionService(
        IRoomRepository roomRepository,
        MatchSessionStore store,
        IGameNotifier notifier,
        GameContentProvider content,
        ILogger<MatchSessionService>? logger = null)
    {
        _roomRepository = roomRepository;
        _store = store;
        _notifier = notifier;
        _content = content;
        _logger = logger ?? NullLogger<MatchSessionService>.Instance;
    }

    public static void ValidateStartParameters(ActiveMiniGameType miniGame, bool isMultiRound, int totalRounds)
    {
        // اعتبارسنجی یکسان مقدار MiniGame در هر دو حالت تک‌راندی و چندراندی (CP-06)
        if (!AllFifteenMiniGames.Contains(miniGame))
            throw new DomainException("مینی‌گیم انتخاب‌شده معتبر نیست.");

        if (isMultiRound && (totalRounds < Match.MinConfigurableRounds || totalRounds > Match.MaxConfigurableRounds))
            throw new DomainException($"تعداد راندها باید بین {Match.MinConfigurableRounds} تا {Match.MaxConfigurableRounds} باشد.");
    }

    public async Task StartMatchForRoomAsync(
        Guid roomId,
        ActiveMiniGameType miniGame = ActiveMiniGameType.FindTheSpy,
        bool isMultiRound = false,
        bool autoTimersEnabled = true,
        int totalRounds = 5,
        CancellationToken cancellationToken = default)
    {
        ValidateStartParameters(miniGame, isMultiRound, totalRounds);

        var room = await _roomRepository.GetByIdAsync(roomId, cancellationToken)
            ?? throw new DomainException("Room not found.");

        var effectiveTotalRounds = isMultiRound ? totalRounds : 1;
        var seed = Random.Shared.Next(1, int.MaxValue);
        var match = Match.CreateFromRoom(room, seed, DateTimeOffset.UtcNow, effectiveTotalRounds);
        match.StartFirstRound();

        var rng = new Random(seed);
        var playerOrder = room.Players.Select(p => p.Id).OrderBy(_ => rng.Next()).ToList();
        var playerNames = room.Players.ToDictionary(p => p.Id, p => p.DisplayName);

        List<ActiveMiniGameType> schedule = isMultiRound
            ? AllFifteenMiniGames.OrderBy(_ => rng.Next()).Take(effectiveTotalRounds).ToList()
            : [miniGame];
        var firstGame = schedule[0];

        var session = new ActiveMatchSession(
            room.Id, room.Code, room.HostPlayerId, isMultiRound, autoTimersEnabled,
            schedule, firstGame, match, playerNames, playerOrder);

        if (isMultiRound)
            AssignPermanentRolesAndMissions(session, rng);
        session.CurrentTwist = PickRoundTwist(session, rng);
        SnapshotRoundStartStandings(session);

        var payload = InitializeRoundMiniGame(session, firstGame);
        InitializeSocialForRound(session);
        ScheduleTimerForCurrentState(session);

        room.MarkInProgress();
        await _roomRepository.SaveChangesAsync(cancellationToken);

        var overview = MapMatchOverview(session);
        var timer = MapTimerDto(session);
        _store.Add(session);

        // از این نقطه به بعد مسابقه در دیتابیس و حافظه قطعی شده است؛
        // خطای شبکه/SignalR نباید باعث خطای کاذب API یا نیمه‌کاره نشان دادن شروع بازی شود (CP-01).
        await NotifyMatchStartBroadcastsSafeAsync(
            room.Id, room.Code, match.Id, firstGame, payload, overview, session, timer, cancellationToken);
    }

    private async Task NotifyMatchStartBroadcastsSafeAsync(
        Guid roomId,
        string roomCode,
        Guid matchId,
        ActiveMiniGameType firstGame,
        RoundBroadcastPayload payload,
        MatchOverviewDto overview,
        ActiveMatchSession session,
        PhaseTimerDto timer,
        CancellationToken cancellationToken)
    {
        try
        {
            await _notifier.NotifyMatchStartedAsync(roomId, roomCode, matchId, firstGame, cancellationToken);
            await BroadcastRoundPayloadAsync(payload, cancellationToken);
            await _notifier.NotifyMatchUpdatedAsync(overview, cancellationToken);
            await BroadcastSocialStateAsync(session, cancellationToken);
            await BroadcastAllPermanentRolesAsync(session, cancellationToken);
            await _notifier.NotifyTimerUpdatedAsync(timer, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Match start broadcasts were cancelled for MatchId={MatchId}, RoomCode={RoomCode}.", matchId, roomCode);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "One or more SignalR broadcasts failed after match commit for MatchId={MatchId}, RoomId={RoomId}, RoomCode={RoomCode}. Clients can recover via reconnect snapshot.",
                matchId, roomId, roomCode);
        }
    }

    public MatchOverviewDto GetMatchOverview(Guid matchId, Guid? viewerPlayerId = null)
    {
        var session = GetSession(matchId);
        lock (session.SyncRoot)
        {
            if (viewerPlayerId.HasValue) EnsureParticipant(session, viewerPlayerId.Value);
            return MapMatchOverview(session);
        }
    }

    public PhaseTimerDto GetTimerState(Guid matchId, Guid? viewerPlayerId = null)
    {
        var session = GetSession(matchId);
        lock (session.SyncRoot)
        {
            if (viewerPlayerId.HasValue) EnsureParticipant(session, viewerPlayerId.Value);
            return MapTimerDto(session);
        }
    }

    public async Task<PhaseTimerDto> ToggleAutoTimersAsync(
        Guid matchId,
        bool enabled,
        Guid? requestingPlayerId = null,
        CancellationToken cancellationToken = default)
    {
        var session = GetSession(matchId);
        PhaseTimerDto timer;

        lock (session.SyncRoot)
        {
            EnsureHostIfSpecified(session, requestingPlayerId);
            EnsureMatchNotPaused(session);

            var now = DateTimeOffset.UtcNow;
            if (session.AutoTimersEnabled == enabled)
            {
                timer = MapTimerDto(session);
            }
            else
            {
                session.AutoTimersEnabled = enabled;
                session.PhaseTimerVersion++;
                session.LastUpdatedUtc = now;

                if (!enabled)
                {
                    if (session.PhaseDeadlineUtc.HasValue)
                    {
                        var remaining = session.PhaseDeadlineUtc.Value - now;
                        session.RemainingTimeWhenPaused = remaining > TimeSpan.Zero ? remaining : TimeSpan.FromSeconds(5);
                    }
                    session.PhaseDeadlineUtc = null;
                }
                else if (session.Match.Status != MatchStatus.Paused)
                {
                    if (session.RemainingTimeWhenPaused.HasValue && session.RemainingTimeWhenPaused.Value > TimeSpan.Zero)
                    {
                        session.PhaseDeadlineUtc = now + session.RemainingTimeWhenPaused.Value;
                        session.RemainingTimeWhenPaused = null;
                    }
                    else
                    {
                        ScheduleTimerForCurrentState(session);
                    }
                }
                timer = MapTimerDto(session);
            }
        }

        await _notifier.NotifyTimerUpdatedAsync(timer, cancellationToken);
        return timer;
    }

    public async Task<MatchOverviewDto> AdvanceToNextRoundAsync(
        Guid matchId,
        Guid? requestingPlayerId = null,
        int? expectedRound = null,
        CancellationToken cancellationToken = default)
    {
        var session = GetSession(matchId);
        RoundBroadcastPayload payload;
        MatchOverviewDto overview;
        PhaseTimerDto timer;

        lock (session.SyncRoot)
        {
            EnsureHostIfSpecified(session, requestingPlayerId);
            EnsureMatchNotPaused(session);

            if (!session.IsMultiRound)
                throw new DomainException("This match is running in single-round mode.");

            if (expectedRound.HasValue && session.Match.CurrentRoundNumber != expectedRound.Value)
                throw new DomainException("راند قبلاً جلو رفته است.");

            session.Social.ExpireRoundRolesAndMissions(session.Match.CurrentRoundNumber);
            session.Match.AdvanceToNextStage();
            session.ResetAndPromotePerRoundRoleEffects();

            var rng = new Random(unchecked(session.Match.Seed + session.Match.CurrentRoundNumber * 773));
            session.CurrentTwist = PickRoundTwist(session, rng);
            SnapshotRoundStartStandings(session);

            var nextMiniGame = session.RoundSchedule[session.Match.CurrentRoundNumber - 1];
            payload = InitializeRoundMiniGame(session, nextMiniGame);
            SyncActivePlayersToCurrentMiniGame(session);
            InitializeSocialForRound(session);
            ScheduleTimerForCurrentState(session);
            session.LastUpdatedUtc = DateTimeOffset.UtcNow;

            AddEventFeed(session, $"🎡 راند {session.Match.CurrentRoundNumber} شروع شد: {GetMiniGameTitleFa(nextMiniGame)}" +
                (session.CurrentTwist != ShowTwistType.Normal ? $" | {PermanentSocialCatalog.GetTwistLabel(session.CurrentTwist)}" : ""));

            overview = MapMatchOverview(session);
            timer = MapTimerDto(session);
        }

        await BroadcastRoundPayloadAsync(payload, cancellationToken);
        await _notifier.NotifyMatchUpdatedAsync(overview, cancellationToken);
        await BroadcastSocialStateAsync(session, cancellationToken);
        await BroadcastAllPermanentRolesAsync(session, cancellationToken);
        await _notifier.NotifyTimerUpdatedAsync(timer, cancellationToken);
        return overview;
    }

    public MatchReconnectSnapshotDto? GetActiveMatchSnapshotForPlayer(Guid playerId)
    {
        var session = _store.FindLatestActiveForPlayer(playerId);
        if (session is null) return null;
        lock (session.SyncRoot)
        {
            if (!session.PlayerNames.ContainsKey(playerId)) return null;
            return BuildReconnectSnapshot(session, playerId);
        }
    }

    public async Task<MatchReconnectSnapshotDto> ReconnectPlayerAsync(Guid matchId, Guid playerId, CancellationToken ct = default)
    {
        var session = GetSession(matchId);
        MatchReconnectSnapshotDto snapshot;
        bool statusChanged;

        lock (session.SyncRoot)
        {
            EnsureParticipant(session, playerId);
            var beforeMatchStatus = session.Match.Status;
            var player = session.Match.Players.FirstOrDefault(p => p.PlayerId == playerId);
            var beforePlayerStatus = player?.Status;

            session.PendingDisconnectDeadlines.Remove(playerId);
            session.LastReconnectUtc[playerId] = DateTimeOffset.UtcNow;
            session.Match.ReconnectPlayer(playerId);
            session.LastUpdatedUtc = DateTimeOffset.UtcNow;

            var afterMatchStatus = session.Match.Status;
            var afterPlayerStatus = player?.Status;
            statusChanged = beforeMatchStatus != afterMatchStatus || beforePlayerStatus != afterPlayerStatus;

            if (beforeMatchStatus == MatchStatus.Paused && afterMatchStatus != MatchStatus.Paused)
                ResumeTimerFromPause(session);

            if (statusChanged)
                SyncActivePlayersToCurrentMiniGame(session);

            snapshot = BuildReconnectSnapshot(session, playerId);
        }

        if (statusChanged)
        {
            await _notifier.NotifyMatchUpdatedAsync(snapshot.Overview, ct);
            await _notifier.NotifyTimerUpdatedAsync(snapshot.Timer, ct);
        }
        return snapshot;
    }

    public async Task CancelPendingDisconnectByRoomCodeAsync(string roomCode, Guid playerId, CancellationToken ct = default)
    {
        var session = _store.FindActiveByRoomCodeForPlayer(roomCode, playerId);
        if (session is null) return;

        bool wasDisconnected;
        lock (session.SyncRoot)
        {
            session.PendingDisconnectDeadlines.Remove(playerId);
            session.LastReconnectUtc[playerId] = DateTimeOffset.UtcNow;
            var player = session.Match.Players.FirstOrDefault(p => p.PlayerId == playerId);
            wasDisconnected = player?.Status == MatchPlayerStatus.Disconnected;
        }

        if (wasDisconnected)
            await ReconnectPlayerAsync(session.MatchId, playerId, ct);
    }

    public async Task MarkPlayerDisconnectedByPlayerIdAsync(Guid playerId, CancellationToken ct = default)
    {
        var session = _store.FindLatestActiveForPlayer(playerId);
        if (session is null) return;
        await MarkPlayerDisconnectedAsync(session.MatchId, playerId, force: false, ct);
    }

    public async Task MarkPlayerDisconnectedByRoomCodeAsync(string roomCode, Guid playerId, CancellationToken ct = default)
    {
        var session = _store.FindActiveByRoomCodeForPlayer(roomCode, playerId);
        if (session is null) return;
        await MarkPlayerDisconnectedAsync(session.MatchId, playerId, force: false, ct);
    }

    public async Task ProcessExpiredDisconnectGraceAsync(Guid matchId, Guid playerId, CancellationToken ct = default)
    {
        var session = _store.Get(matchId);
        if (session is null) return;

        bool shouldDisconnect;
        lock (session.SyncRoot)
        {
            if (!session.PendingDisconnectDeadlines.TryGetValue(playerId, out var deadline) ||
                deadline > DateTimeOffset.UtcNow)
            {
                return;
            }
            session.PendingDisconnectDeadlines.Remove(playerId);
            shouldDisconnect = true;
        }

        if (shouldDisconnect)
            await MarkPlayerDisconnectedAsync(matchId, playerId, force: true, ct);
    }

    public async Task<MatchOverviewDto> MarkPlayerDisconnectedAsync(Guid matchId, Guid playerId, bool force = false, CancellationToken ct = default)
    {
        var session = GetSession(matchId);
        MatchOverviewDto overview;
        PhaseTimerDto? timer = null;
        ArcadePublicStateDto? arcadePub = null;
        List<ArcadePrivateStateDto>? arcadePrivs = null;
        FindTheSpyPublicStateDto? ftsPub = null;
        GrandRevealStateDto? reveal = null;
        bool statusChanged;
        bool hostChanged = false;
        bool shouldMarkRoomCompleted = false;

        lock (session.SyncRoot)
        {
            if (!session.PlayerNames.ContainsKey(playerId))
                return MapMatchOverview(session);

            var now = DateTimeOffset.UtcNow;
            if (!force && session.LastReconnectUtc.TryGetValue(playerId, out var lastReconnect) && now - lastReconnect < TimeSpan.FromSeconds(1.5))
                return MapMatchOverview(session);

            // مهلت ۲۰ ثانیه‌ای برای قطع اتصال غیرمجبوری (مثلاً رفتن تلگرام به پس‌زمینه)
            if (!force)
            {
                if (!session.PendingDisconnectDeadlines.ContainsKey(playerId))
                    session.PendingDisconnectDeadlines[playerId] = now.Add(DisconnectGracePeriod);
                return MapMatchOverview(session);
            }

            session.PendingDisconnectDeadlines.Remove(playerId);

            var beforeMatchStatus = session.Match.Status;
            var player = session.Match.Players.FirstOrDefault(p => p.PlayerId == playerId);
            var beforePlayerStatus = player?.Status;

            session.Match.MarkPlayerDisconnected(playerId);
            session.LastUpdatedUtc = now;

            // انتقال خودکار میزبانی به بازیکن متصل بعدی اگر میزبان قطع شد
            if (session.HostPlayerId == playerId)
            {
                var nextHost = session.PlayerOrder
                    .FirstOrDefault(id => id != playerId &&
                        session.Match.Players.Any(p => p.PlayerId == id && p.Status is MatchPlayerStatus.Active or MatchPlayerStatus.Jailed));
                if (nextHost != Guid.Empty)
                {
                    session.HostPlayerId = nextHost;
                    hostChanged = true;
                    AddEventFeed(session, $"👑 میزبانی به‌دلیل قطع اتصال به «{session.PlayerNames[nextHost]}» منتقل شد.");
                }
            }

            var afterMatchStatus = session.Match.Status;
            var afterPlayerStatus = player?.Status;
            statusChanged = beforeMatchStatus != afterMatchStatus || beforePlayerStatus != afterPlayerStatus || hostChanged;

            if (beforeMatchStatus != MatchStatus.Paused && afterMatchStatus == MatchStatus.Paused)
            {
                PauseTimer(session, now);
                timer = MapTimerDto(session);
            }
            else if (statusChanged && afterMatchStatus is MatchStatus.RoundActive or MatchStatus.FinalActive)
            {
                var prevArcadePhase = session.ArcadeGame?.GetPublicSnapshot().PhaseCode;
                var prevFtsPhase = session.FindTheSpy?.Phase;
                var prevFtsTurn = session.FindTheSpy?.CurrentTurnPlayerId;

                SyncActivePlayersToCurrentMiniGame(session);

                if (session.ArcadeGame is not null)
                {
                    var newPhase = session.ArcadeGame.GetPublicSnapshot().PhaseCode;
                    if (newPhase != prevArcadePhase)
                    {
                        arcadePub = MapArcadePublicState(session, session.ArcadeGame);
                        arcadePrivs = session.PlayerOrder.Select(id => MapArcadePrivateState(session, session.ArcadeGame, id)).ToList();
                        var settled = SettleCurrentRoundIfCompleted(session, out shouldMarkRoomCompleted);
                        ScheduleTimerForCurrentState(session);
                        timer = MapTimerDto(session);
                        if (settled is not null && session.GrandRevealPhase == GrandRevealPhase.RoleGuessing)
                            reveal = MapGrandRevealState(session);
                    }
                }
                else if (session.FindTheSpy is not null)
                {
                    ftsPub = MapFindTheSpyState(session);
                    if (session.FindTheSpy.Phase != prevFtsPhase || session.FindTheSpy.CurrentTurnPlayerId != prevFtsTurn)
                    {
                        var settled = SettleCurrentRoundIfCompleted(session, out shouldMarkRoomCompleted);
                        ScheduleTimerForCurrentState(session);
                        timer = MapTimerDto(session);
                        if (settled is not null && session.GrandRevealPhase == GrandRevealPhase.RoleGuessing)
                            reveal = MapGrandRevealState(session);
                    }
                }
            }

            overview = MapMatchOverview(session);
        }

        if (shouldMarkRoomCompleted) await CompleteRoomInDbSafeAsync(session, ct);
        if (arcadePub is not null) await _notifier.NotifyArcadePublicStateAsync(arcadePub, ct);
        if (arcadePrivs is not null)
            foreach (var p in arcadePrivs) await _notifier.NotifyArcadePrivateStateAsync(p, ct);
        if (ftsPub is not null) await _notifier.NotifyFindTheSpyStateAsync(ftsPub, ct);
        if (reveal is not null) await _notifier.NotifyGrandRevealStateAsync(reveal, ct);
        if (statusChanged) await _notifier.NotifyMatchUpdatedAsync(overview, ct);
        if (timer is not null) await _notifier.NotifyTimerUpdatedAsync(timer, ct);

        return overview;
    }

    public async Task CloseAbandonedRoomSafeAsync(Guid roomId, CancellationToken ct = default)
    {
        try
        {
            var room = await _roomRepository.GetByIdAsync(roomId, ct);
            if (room is not null && room.Status == RoomStatus.InProgress)
            {
                room.Complete();
                await _roomRepository.SaveChangesAsync(ct);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to close abandoned room {RoomId} in database.", roomId);
        }
    }

    public async Task HandleExpiredTimerAsync(Guid matchId, int expectedVersion, CancellationToken ct = default)
    {
        var session = _store.Get(matchId);
        if (session is null) return;

        ActiveMiniGameType miniGame;
        bool isArcade;
        bool isGrandRevealGuessing;
        FindTheSpyPhase? ftsPhase = null;
        Guid? ftsTurnPlayerId = null;
        Guid? ftsSpyId = null;
        FakeItPhase? fakePhase = null;
        int fakeSubmittedCount = 0;
        int fakeVotedCount = 0;
        WhoWouldPhase? wwPhase = null;
        int wwVotedCount = 0;
        int extCount;

        lock (session.SyncRoot)
        {
            var now = DateTimeOffset.UtcNow;
            if (!session.AutoTimersEnabled ||
                session.PhaseTimerVersion != expectedVersion ||
                !session.PhaseDeadlineUtc.HasValue ||
                session.PhaseDeadlineUtc.Value > now ||
                session.Match.Status is MatchStatus.Cancelled or MatchStatus.Paused)
            {
                return;
            }

            isGrandRevealGuessing = session.GrandRevealPhase == GrandRevealPhase.RoleGuessing;
            if (session.Match.Status == MatchStatus.Completed && !isGrandRevealGuessing)
                return;

            extCount = session.PhaseExtensionCount;
            miniGame = session.ActiveMiniGame;
            isArcade = session.ArcadeGame is not null && !session.ArcadeGame.IsCompleted;

            if (miniGame == ActiveMiniGameType.FindTheSpy && session.FindTheSpy is not null)
            {
                ftsPhase = session.FindTheSpy.Phase;
                ftsTurnPlayerId = session.FindTheSpy.CurrentTurnPlayerId;
                ftsSpyId = session.FindTheSpy.SpyPlayerId;
            }
            else if (miniGame == ActiveMiniGameType.FakeIt && session.FakeIt is not null)
            {
                fakePhase = session.FakeIt.Phase;
                fakeSubmittedCount = session.FakeItSubmittedPlayerIds.Count;
                fakeVotedCount = session.FakeItVotedPlayerIds.Count;
            }
            else if (miniGame == ActiveMiniGameType.WhoWould && session.WhoWould is not null)
            {
                wwPhase = session.WhoWould.Phase;
                wwVotedCount = session.WhoWouldVotedPlayerIds.Count;
            }
        }

        try
        {
            if (isGrandRevealGuessing)
            {
                await FinalizeGrandRevealInternalAsync(matchId, null, expectedVersion, ct);
                return;
            }
            if (isArcade)
            {
                await AdvanceArcadeInternalAsync(matchId, null, null, expectedVersion, ct);
                return;
            }
            if (miniGame == ActiveMiniGameType.FindTheSpy && ftsPhase.HasValue)
            {
                switch (ftsPhase.Value)
                {
                    case FindTheSpyPhase.RoleReveal:
                        await MutateFindTheSpyInternalAsync(matchId, g => g.StartClueSubmission(), true, null, null, expectedVersion, ct);
                        return;
                    case FindTheSpyPhase.ClueSubmission when ftsTurnPlayerId.HasValue:
                        await MutateFindTheSpyInternalAsync(matchId, g => g.RecordClueTimeout(ftsTurnPlayerId.Value), true, null, null, expectedVersion, ct);
                        return;
                    case FindTheSpyPhase.DiscussionAndVoting:
                        await MutateFindTheSpyInternalAsync(matchId, g => g.EnterVotePreparation(), true, null, null, expectedVersion, ct);
                        return;
                    case FindTheSpyPhase.VotePreparation:
                    case FindTheSpyPhase.RunoffVoting:
                        await MutateFindTheSpyInternalAsync(matchId, g => g.ResolveVoting(), true, null, null, expectedVersion, ct);
                        return;
                    case FindTheSpyPhase.SpyGuess when ftsSpyId.HasValue:
                        await MutateFindTheSpyInternalAsync(matchId, g => g.RecordSpyGuessTimeout(), true, null, null, expectedVersion, ct);
                        return;
                }
            }
            else if (miniGame == ActiveMiniGameType.FakeIt && fakePhase.HasValue)
            {
                switch (fakePhase.Value)
                {
                    case FakeItPhase.QuestionReveal:
                        await StartFakeSubmissionInternalAsync(matchId, null, null, expectedVersion, ct);
                        return;
                    case FakeItPhase.FakeSubmission:
                        if (fakeSubmittedCount < 2)
                        {
                            if (extCount >= MaxPhaseExtensions)
                            {
                                await SkipFakeItQuestionInternalAsync(matchId, expectedVersion, "به دلیل کافی نبودن پاسخ‌ها، این سؤال رد شد.", ct);
                                return;
                            }
                            await ExtendTimerWithFakeItNoticeAsync(matchId, expectedVersion, 25, $"حداقل ۲ پاسخ لازم است (تمدید {extCount + 1}/{MaxPhaseExtensions}).", ct);
                            return;
                        }
                        await StartFakeVotingInternalAsync(matchId, null, null, expectedVersion, ct);
                        return;
                    case FakeItPhase.Voting:
                        if (fakeVotedCount == 0)
                        {
                            if (extCount >= MaxPhaseExtensions)
                            {
                                await SkipFakeItQuestionInternalAsync(matchId, expectedVersion, "هیچ رأیی ثبت نشد؛ سؤال رد شد.", ct);
                                return;
                            }
                            await ExtendTimerWithFakeItNoticeAsync(matchId, expectedVersion, 20, $"هنوز رأیی ثبت نشده است (تمدید {extCount + 1}/{MaxPhaseExtensions}).", ct);
                            return;
                        }
                        await ResolveFakeQuestionInternalAsync(matchId, null, null, expectedVersion, ct);
                        return;
                    case FakeItPhase.QuestionResult:
                        await AdvanceFakeItInternalAsync(matchId, null, null, expectedVersion, ct);
                        return;
                }
            }
            else if (miniGame == ActiveMiniGameType.WhoWould && wwPhase.HasValue)
            {
                switch (wwPhase.Value)
                {
                    case WhoWouldPhase.QuestionReveal:
                        await StartWhoWouldSelectionInternalAsync(matchId, null, null, expectedVersion, ct);
                        return;
                    case WhoWouldPhase.Selection:
                        if (wwVotedCount == 0)
                        {
                            if (extCount >= MaxPhaseExtensions)
                            {
                                await SkipWhoWouldQuestionInternalAsync(matchId, expectedVersion, ct);
                                return;
                            }
                            await ExtendTimerOnlyAsync(matchId, expectedVersion, 20, $"انتخاب بازیکن (تمدید {extCount + 1}/{MaxPhaseExtensions})", ct);
                            return;
                        }
                        await ResolveWhoWouldQuestionInternalAsync(matchId, null, null, expectedVersion, ct);
                        return;
                    case WhoWouldPhase.QuestionResult:
                        await AdvanceWhoWouldInternalAsync(matchId, null, null, expectedVersion, ct);
                        return;
                }
            }
        }
        catch (DomainException)
        {
            await ExtendTimerOnlyAsync(matchId, expectedVersion, 15, "تمدید خودکار زمان", ct);
        }
    }

    private static void ScheduleTimerForCurrentState(ActiveMatchSession session)
    {
        var now = DateTimeOffset.UtcNow;
        session.PhaseTimerVersion++;
        session.PhaseExtensionCount = 0;
        session.RemainingTimeWhenPaused = null;

        if (!session.AutoTimersEnabled || session.Match.Status is MatchStatus.Cancelled or MatchStatus.Paused)
        {
            session.PhaseDeadlineUtc = null;
            session.PhaseDurationSeconds = null;
            session.PhaseTimerLabel = null;
            return;
        }
        if (session.GrandRevealPhase == GrandRevealPhase.RoleGuessing)
        {
            session.PhaseDurationSeconds = 75;
            session.PhaseDeadlineUtc = now.AddSeconds(75);
            session.PhaseTimerLabel = "حدس نقش‌های مخفی (افشای بزرگ)";
            return;
        }
        if (session.Match.Status == MatchStatus.Completed || session.Match.Status == MatchStatus.RoundResults)
        {
            session.PhaseDeadlineUtc = null;
            session.PhaseDurationSeconds = null;
            session.PhaseTimerLabel = null;
            return;
        }

        var (seconds, label) = GetPhaseDuration(session);
        if (!seconds.HasValue)
        {
            session.PhaseDeadlineUtc = null;
            session.PhaseDurationSeconds = null;
            session.PhaseTimerLabel = null;
            return;
        }

        var baseSeconds = session.ArcadeGame is not null && session.ActiveMiniGame != ActiveMiniGameType.HotPotato
            ? Math.Max(14, (int)Math.Round(seconds.Value * 1.35))
            : seconds.Value;

        var adjusted = session.CurrentTwist == ShowTwistType.SpeedRound
            ? Math.Max(12, (int)Math.Round(baseSeconds * 0.8))
            : baseSeconds;

        session.PhaseDurationSeconds = adjusted;
        session.PhaseDeadlineUtc = now.AddSeconds(adjusted);
        session.PhaseTimerLabel = label;
    }

    private static (int? Seconds, string? Label) GetPhaseDuration(ActiveMatchSession session)
    {
        if (session.ArcadeGame is not null)
            return session.ArcadeGame.GetCurrentPhaseTimer();

        return session.ActiveMiniGame switch
        {
            ActiveMiniGameType.FindTheSpy when session.FindTheSpy is not null => session.FindTheSpy.Phase switch
            {
                FindTheSpyPhase.RoleReveal => (18, "مشاهده نقش‌ها"),
                FindTheSpyPhase.ClueSubmission => (45, "ثبت سرنخ نوبتی"),
                FindTheSpyPhase.DiscussionAndVoting => (100, "بحث و رأی‌گیری"),
                FindTheSpyPhase.VotePreparation => (15, "آماده‌سازی رأی‌گیری"),
                FindTheSpyPhase.RunoffVoting => (35, "رأی‌گیری دور دوم"),
                FindTheSpyPhase.SpyGuess => (40, "حدس نهایی جاسوس"),
                _ => (null, null)
            },
            ActiveMiniGameType.FakeIt when session.FakeIt is not null => session.FakeIt.Phase switch
            {
                FakeItPhase.QuestionReveal => (16, "خواندن سؤال"),
                FakeItPhase.FakeSubmission => (55, "ثبت پاسخ جعلی"),
                FakeItPhase.Voting => (40, "انتخاب پاسخ واقعی"),
                FakeItPhase.QuestionResult => (15, "نمایش نتیجه سؤال"),
                _ => (null, null)
            },
            ActiveMiniGameType.WhoWould when session.WhoWould is not null => session.WhoWould.Phase switch
            {
                WhoWouldPhase.QuestionReveal => (14, "خواندن سؤال"),
                WhoWouldPhase.Selection => (35, "انتخاب بازیکن"),
                WhoWouldPhase.QuestionResult => (15, "نمایش نتیجه سؤال"),
                _ => (null, null)
            },
            _ => (null, null)
        };
    }

    private static void PauseTimer(ActiveMatchSession session, DateTimeOffset now)
    {
        session.PhaseTimerVersion++;
        if (session.PhaseDeadlineUtc.HasValue)
        {
            var remaining = session.PhaseDeadlineUtc.Value - now;
            session.RemainingTimeWhenPaused = remaining > TimeSpan.Zero ? remaining : TimeSpan.FromSeconds(5);
        }
        session.PhaseDeadlineUtc = null;
    }

    private static void ResumeTimerFromPause(ActiveMatchSession session)
    {
        if (!session.AutoTimersEnabled) return;
        if (session.RemainingTimeWhenPaused.HasValue && session.RemainingTimeWhenPaused.Value > TimeSpan.Zero)
        {
            session.PhaseTimerVersion++;
            session.PhaseDeadlineUtc = DateTimeOffset.UtcNow + session.RemainingTimeWhenPaused.Value;
            session.RemainingTimeWhenPaused = null;
        }
        else
        {
            ScheduleTimerForCurrentState(session);
        }
    }

    private async Task ExtendTimerOnlyAsync(Guid matchId, int expectedVersion, int seconds, string label, CancellationToken ct)
    {
        var session = _store.Get(matchId);
        if (session is null) return;
        PhaseTimerDto? timer = null;
        lock (session.SyncRoot)
        {
            if (session.PhaseTimerVersion != expectedVersion) return;
            session.PhaseExtensionCount++;
            session.PhaseTimerVersion++;
            session.PhaseDurationSeconds = seconds;
            session.PhaseDeadlineUtc = DateTimeOffset.UtcNow.AddSeconds(seconds);
            session.PhaseTimerLabel = label;
            timer = MapTimerDto(session);
        }
        if (timer is not null) await _notifier.NotifyTimerUpdatedAsync(timer, ct);
    }

    private async Task ExtendTimerWithFakeItNoticeAsync(Guid matchId, int expectedVersion, int seconds, string notice, CancellationToken ct)
    {
        var session = _store.Get(matchId);
        if (session is null) return;
        FakeItPublicStateDto? fakeState = null;
        PhaseTimerDto? timer = null;
        lock (session.SyncRoot)
        {
            if (session.PhaseTimerVersion != expectedVersion) return;
            session.PhaseExtensionCount++;
            session.FakeItNotice = notice;
            session.PhaseTimerVersion++;
            session.PhaseDurationSeconds = seconds;
            session.PhaseDeadlineUtc = DateTimeOffset.UtcNow.AddSeconds(seconds);
            if (session.FakeIt is not null) fakeState = MapFakeItState(session);
            timer = MapTimerDto(session);
        }
        if (fakeState is not null) await _notifier.NotifyFakeItStateAsync(fakeState, ct);
        if (timer is not null) await _notifier.NotifyTimerUpdatedAsync(timer, ct);
    }

    private ActiveMatchSession GetSession(Guid matchId) =>
        _store.Get(matchId) ?? throw new DomainException("Active match session not found.");

    private static void EnsureParticipant(ActiveMatchSession session, Guid playerId)
    {
        if (!session.PlayerNames.ContainsKey(playerId))
            throw new DomainException("بازیکن در این مسابقه عضو نیست.");
    }

    private static void EnsureHostIfSpecified(ActiveMatchSession session, Guid? requestingPlayerId)
    {
        if (requestingPlayerId.HasValue && requestingPlayerId.Value != session.HostPlayerId)
            throw new UnauthorizedAccessException("فقط میزبان اتاق مجاز به انجام این عملیات است.");
    }

    private static void EnsureMatchNotPaused(ActiveMatchSession session)
    {
        if (session.Match.Status == MatchStatus.Paused)
            throw new DomainException("مسابقه به دلیل قطع اتصال بازیکنان متوقف (Paused) است.");
    }

    private static void SyncActivePlayersToCurrentMiniGame(ActiveMatchSession session)
    {
        var activeIds = session.Match.Players
            .Where(p => p.Status is MatchPlayerStatus.Active or MatchPlayerStatus.Jailed)
            .Select(p => p.PlayerId)
            .ToHashSet();
        if (activeIds.Count == 0) return;
        session.ArcadeGame?.SetActivePlayers(activeIds);
        session.FindTheSpy?.SkipDisconnectedTurns(activeIds);
    }

    private async Task CompleteRoomInDbSafeAsync(ActiveMatchSession session, CancellationToken ct)
    {
        try
        {
            var room = await _roomRepository.GetByIdAsync(session.RoomId, ct);
            if (room is not null && room.Status == RoomStatus.InProgress)
            {
                room.Complete();
                await _roomRepository.SaveChangesAsync(ct);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to mark room {RoomId} (Code={RoomCode}) as Completed in database for match {MatchId}.",
                session.RoomId, session.RoomCode, session.MatchId);
        }
    }

    private static void SaveCompletedHistoryLocked(ActiveMatchSession session, MatchSessionStore store)
    {
        var board = MapMatchOverview(session).Leaderboard;
        store.SaveCompletedSummary(new CompletedMatchRecord(
            session.MatchId, session.RoomId, session.RoomCode, session.Match.TotalRounds,
            session.CompletedAtUtc ?? DateTimeOffset.UtcNow, board));
    }

    private static void SnapshotRoundStartStandings(ActiveMatchSession session)
    {
        session.RoundStartBottomHalfIds.Clear();
        if (session.Match.CurrentRoundNumber <= 1)
        {
            session.RoundStartCrownHolderId = null;
            return;
        }
        var board = session.Match.GetFinalLeaderboard();
        session.RoundStartCrownHolderId = board.Count > 0 && board[0].TotalCp > 0 ? board[0].PlayerId : null;
        var halfIdx = board.Count / 2;
        foreach (var p in board.Skip(halfIdx)) session.RoundStartBottomHalfIds.Add(p.PlayerId);
    }

    private static Dictionary<Guid, int> ComputeRankMap(IReadOnlyDictionary<Guid, decimal> scores)
    {
        var ordered = scores.OrderByDescending(kv => kv.Value).ToList();
        var map = new Dictionary<Guid, int>();
        var currentRank = 1;
        for (var i = 0; i < ordered.Count; i++)
        {
            if (i > 0 && ordered[i].Value < ordered[i - 1].Value) currentRank = i + 1;
            map[ordered[i].Key] = currentRank;
        }
        return map;
    }

    private static List<T> SelectPrompts<T>(IReadOnlyList<T> bank, Func<T, Guid> idSelector, HashSet<Guid> usedIds, int count, Random rng)
    {
        var unused = bank.Where(item => !usedIds.Contains(idSelector(item))).OrderBy(_ => rng.Next()).ToList();
        if (unused.Count >= count) return unused.Take(count).ToList();
        var selectedIds = unused.Select(idSelector).ToHashSet();
        var fallback = bank.Where(item => !selectedIds.Contains(idSelector(item))).OrderBy(_ => rng.Next()).Take(count - unused.Count);
        return unused.Concat(fallback).ToList();
    }

    private async Task BroadcastRoundPayloadAsync(RoundBroadcastPayload payload, CancellationToken ct)
    {
        if (payload.FindTheSpyPrivates is not null)
            foreach (var p in payload.FindTheSpyPrivates) await _notifier.NotifyFindTheSpyPrivateInfoAsync(p, ct);
        if (payload.FindTheSpyState is not null) await _notifier.NotifyFindTheSpyStateAsync(payload.FindTheSpyState, ct);
        if (payload.FakeItState is not null) await _notifier.NotifyFakeItStateAsync(payload.FakeItState, ct);
        if (payload.WhoWouldState is not null) await _notifier.NotifyWhoWouldStateAsync(payload.WhoWouldState, ct);
        if (payload.ArcadePublic is not null) await _notifier.NotifyArcadePublicStateAsync(payload.ArcadePublic, ct);
        if (payload.ArcadePrivates is not null)
            foreach (var ap in payload.ArcadePrivates) await _notifier.NotifyArcadePrivateStateAsync(ap, ct);
    }

    private sealed record RoundBroadcastPayload(
        FindTheSpyPublicStateDto? FindTheSpyState = null,
        IReadOnlyList<FindTheSpyPrivateInfoDto>? FindTheSpyPrivates = null,
        FakeItPublicStateDto? FakeItState = null,
        WhoWouldPublicStateDto? WhoWouldState = null,
        ArcadePublicStateDto? ArcadePublic = null,
        IReadOnlyList<ArcadePrivateStateDto>? ArcadePrivates = null);
}