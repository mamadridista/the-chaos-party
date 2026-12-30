using ChaosParty.Domain.Enums;
using ChaosParty.Domain.Exceptions;
using ChaosParty.Domain.MiniGames.FakeIt;
using ChaosParty.Domain.MiniGames.FindTheSpy;
using ChaosParty.Domain.MiniGames.WhoWould;
using ChaosParty.Domain.Social;

namespace ChaosParty.Application.Matches;

public sealed partial class MatchSessionService
{
    public (FindTheSpyPublicStateDto PublicState, FindTheSpyPrivateInfoDto PrivateInfo) GetStateForPlayer(Guid matchId, Guid playerId)
    {
        var session = GetSession(matchId);
        lock (session.SyncRoot)
        {
            EnsureParticipant(session, playerId);
            var game = GetFindTheSpy(session);
            var info = game.GetPrivateInfoFor(playerId);
            return (MapFindTheSpyState(session), new FindTheSpyPrivateInfoDto(matchId, playerId, info.IsSpy, info.Category, info.SecretWord));
        }
    }

    public Task<FindTheSpyPublicStateDto> StartCluesAsync(Guid matchId, Guid? requestingPlayerId = null, string? expectedPhase = null, CancellationToken ct = default) =>
        MutateFindTheSpyInternalAsync(matchId, g => g.StartClueSubmission(), true, requestingPlayerId, expectedPhase, null, ct);

    public Task<FindTheSpyPublicStateDto> SubmitClueAsync(Guid matchId, Guid playerId, string clueText, CancellationToken ct = default) =>
        MutateFindTheSpyInternalAsync(matchId, g => g.SubmitClue(playerId, clueText), true, null, null, null, ct);

    public Task<FindTheSpyPublicStateDto> CastVoteAsync(Guid matchId, Guid voterId, Guid targetPlayerId, CancellationToken ct = default) =>
        MutateFindTheSpyInternalAsync(matchId, g => g.CastVote(voterId, targetPlayerId), false, null, null, null, ct);

    public Task<FindTheSpyPublicStateDto> EnterVotePreparationAsync(Guid matchId, Guid? requestingPlayerId = null, string? expectedPhase = null, CancellationToken ct = default) =>
        MutateFindTheSpyInternalAsync(matchId, g => g.EnterVotePreparation(), true, requestingPlayerId, expectedPhase, null, ct);

    public Task<FindTheSpyPublicStateDto> ResolveVotingAsync(Guid matchId, Guid? requestingPlayerId = null, string? expectedPhase = null, CancellationToken ct = default) =>
        MutateFindTheSpyInternalAsync(matchId, g => g.ResolveVoting(), true, requestingPlayerId, expectedPhase, null, ct);

    public Task<FindTheSpyPublicStateDto> SubmitSpyGuessAsync(Guid matchId, Guid playerId, string guess, CancellationToken ct = default) =>
        MutateFindTheSpyInternalAsync(matchId, g => g.SubmitSpyGuess(playerId, guess), true, null, null, null, ct);

    private async Task<FindTheSpyPublicStateDto> MutateFindTheSpyInternalAsync(
        Guid matchId, Action<FindTheSpyGame> action, bool rescheduleTimer,
        Guid? hostCheckPlayerId, string? expectedPhase, int? expectedTimerVersion, CancellationToken ct)
    {
        var session = GetSession(matchId);
        FindTheSpyPublicStateDto state;
        MatchOverviewDto? overview;
        PhaseTimerDto? timer = null;
        GrandRevealStateDto? reveal = null;
        bool shouldCompleteRoom = false;

        lock (session.SyncRoot)
        {
            if (expectedTimerVersion.HasValue && session.PhaseTimerVersion != expectedTimerVersion.Value)
                return MapFindTheSpyState(session);

            EnsureHostIfSpecified(session, hostCheckPlayerId);
            EnsureMatchNotPaused(session);

            var game = GetFindTheSpy(session);
            var prevPhase = game.Phase;
            if (!string.IsNullOrWhiteSpace(expectedPhase) &&
                !string.Equals(game.Phase.ToString(), expectedPhase, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(((int)game.Phase).ToString(), expectedPhase, StringComparison.Ordinal))
            {
                throw new DomainException("مرحله قبلاً جلو رفته است.");
            }

            action(game);
            SyncActivePlayersToCurrentMiniGame(session);
            session.LastUpdatedUtc = DateTimeOffset.UtcNow;
            state = MapFindTheSpyState(session);
            overview = SettleCurrentRoundIfCompleted(session, out shouldCompleteRoom);
            if (rescheduleTimer || game.Phase != prevPhase || overview is not null)
            {
                ScheduleTimerForCurrentState(session);
                timer = MapTimerDto(session);
                overview ??= MapMatchOverview(session);
            }
            if (session.GrandRevealPhase == GrandRevealPhase.RoleGuessing)
                reveal = MapGrandRevealState(session);
        }

        if (shouldCompleteRoom) await CompleteRoomInDbSafeAsync(session, ct);
        await _notifier.NotifyFindTheSpyStateAsync(state, ct);
        if (overview is not null)
        {
            await _notifier.NotifyMatchUpdatedAsync(overview, ct);
            await BroadcastSocialStateAsync(session, ct);
            await BroadcastAllPermanentRolesAsync(session, ct);
        }
        if (reveal is not null) await _notifier.NotifyGrandRevealStateAsync(reveal, ct);
        if (timer is not null) await _notifier.NotifyTimerUpdatedAsync(timer, ct);
        return state;
    }

    public FakeItPublicStateDto GetFakeItState(Guid matchId, Guid? viewerPlayerId = null)
    {
        var session = GetSession(matchId);
        lock (session.SyncRoot)
        {
            if (viewerPlayerId.HasValue) EnsureParticipant(session, viewerPlayerId.Value);
            _ = GetFakeIt(session);
            return MapFakeItState(session);
        }
    }

    public Task<FakeItPublicStateDto> StartFakeSubmissionAsync(Guid matchId, Guid? requestingPlayerId = null, string? expectedPhase = null, CancellationToken ct = default) =>
        StartFakeSubmissionInternalAsync(matchId, requestingPlayerId, expectedPhase, null, ct);

    private Task<FakeItPublicStateDto> StartFakeSubmissionInternalAsync(Guid matchId, Guid? hostId, string? expectedPhase, int? expectedTimerVersion, CancellationToken ct) =>
        MutateFakeItInternalAsync(matchId, (session, game) =>
        {
            game.StartFakeSubmission();
            session.FakeItSubmittedPlayerIds.Clear();
            session.FakeItVotedPlayerIds.Clear();
            session.FakeItCurrentVotes.Clear();
            session.FakeItOptionOrders.Remove(game.CurrentQuestionIndex);
            session.FakeItNotice = null;
        }, true, hostId, expectedPhase, expectedTimerVersion, ct);

    public Task<FakeItPublicStateDto> SubmitFakeAnswerAsync(Guid matchId, Guid playerId, string fakeText, CancellationToken ct = default) =>
        MutateFakeItInternalAsync(matchId, (session, game) =>
        {
            game.SubmitFakeAnswer(playerId, fakeText);
            session.FakeItSubmittedPlayerIds.Add(playerId);

            // جلو رفتن خودکار به رأی‌گیری وقتی همه بازیکنان حاضر پاسخ جعلی خود را ثبت کردند
            var activeIds = GetActivePlayerIds(session);
            if (activeIds.Count > 0 && activeIds.All(session.FakeItSubmittedPlayerIds.Contains))
            {
                TryTransitionFakeItToVotingLocked(session, game);
            }
        }, false, null, null, null, ct);

    public Task<FakeItPublicStateDto> StartFakeVotingAsync(Guid matchId, Guid? requestingPlayerId = null, string? expectedPhase = null, CancellationToken ct = default) =>
        StartFakeVotingInternalAsync(matchId, requestingPlayerId, expectedPhase, null, ct);

    private Task<FakeItPublicStateDto> StartFakeVotingInternalAsync(Guid matchId, Guid? hostId, string? expectedPhase, int? expectedTimerVersion, CancellationToken ct) =>
        MutateFakeItInternalAsync(matchId, TryTransitionFakeItToVotingLocked, true, hostId, expectedPhase, expectedTimerVersion, ct);

    private void TryTransitionFakeItToVotingLocked(ActiveMatchSession session, FakeItGame game)
    {
        var started = game.BuildOptionsAndStartVoting();
        if (!started)
        {
            var replacement = PickReplacementFakeItPrompt(session);
            game.ReplaceCurrentPrompt(replacement);
            session.UsedFakeItPromptIds.Add(replacement.PromptId);
            session.FakeItSubmittedPlayerIds.Clear();
            session.FakeItVotedPlayerIds.Clear();
            session.FakeItCurrentVotes.Clear();
            session.FakeItOptionOrders.Remove(game.CurrentQuestionIndex);
            session.FakeItNotice = "به دلیل کمتر بودن تعداد پاسخ‌های جعلی یکتا از ۲ عدد، سؤال جدید جایگزین شد.";
            return;
        }
        session.FakeItVotedPlayerIds.Clear();
        session.FakeItCurrentVotes.Clear();
        session.FakeItNotice = null;
        session.FakeItOptionOrders[game.CurrentQuestionIndex] = game.CurrentOptions.Select(o => o.OptionId).OrderBy(_ => Random.Shared.Next()).ToList();
    }

    public Task<FakeItPublicStateDto> CastFakeVoteAsync(Guid matchId, Guid voterId, Guid optionId, CancellationToken ct = default) =>
        MutateFakeItInternalAsync(matchId, (session, game) =>
        {
            game.CastVote(voterId, optionId);
            session.FakeItVotedPlayerIds.Add(voterId);
            session.FakeItCurrentVotes[voterId] = optionId;

            // جلو رفتن خودکار به نتیجه سؤال وقتی همه بازیکنان حاضر رأی دادند
            var activeIds = GetActivePlayerIds(session);
            if (activeIds.Count > 0 && activeIds.All(session.FakeItVotedPlayerIds.Contains))
            {
                game.ResolveCurrentQuestion();
            }
        }, false, null, null, null, ct);

    public Task<FakeItPublicStateDto> ResolveFakeQuestionAsync(Guid matchId, Guid? requestingPlayerId = null, string? expectedPhase = null, CancellationToken ct = default) =>
        ResolveFakeQuestionInternalAsync(matchId, requestingPlayerId, expectedPhase, null, ct);

    private Task<FakeItPublicStateDto> ResolveFakeQuestionInternalAsync(Guid matchId, Guid? hostId, string? expectedPhase, int? expectedTimerVersion, CancellationToken ct) =>
        MutateFakeItInternalAsync(matchId, (_, game) => game.ResolveCurrentQuestion(), true, hostId, expectedPhase, expectedTimerVersion, ct);

    public Task<FakeItPublicStateDto> AdvanceFakeItAsync(Guid matchId, Guid? requestingPlayerId = null, string? expectedPhase = null, CancellationToken ct = default) =>
        AdvanceFakeItInternalAsync(matchId, requestingPlayerId, expectedPhase, null, ct);

    private Task<FakeItPublicStateDto> AdvanceFakeItInternalAsync(Guid matchId, Guid? hostId, string? expectedPhase, int? expectedTimerVersion, CancellationToken ct) =>
        MutateFakeItInternalAsync(matchId, (session, game) =>
        {
            game.AdvanceToNextQuestionOrComplete();
            session.FakeItSubmittedPlayerIds.Clear();
            session.FakeItVotedPlayerIds.Clear();
            session.FakeItCurrentVotes.Clear();
            session.FakeItNotice = null;
        }, true, hostId, expectedPhase, expectedTimerVersion, ct);

    private Task<FakeItPublicStateDto> SkipFakeItQuestionInternalAsync(Guid matchId, int expectedTimerVersion, string notice, CancellationToken ct) =>
        MutateFakeItInternalAsync(matchId, (session, game) =>
        {
            game.SkipCurrentQuestion();
            session.FakeItSubmittedPlayerIds.Clear();
            session.FakeItVotedPlayerIds.Clear();
            session.FakeItCurrentVotes.Clear();
            session.FakeItNotice = notice;
        }, true, null, null, expectedTimerVersion, ct);

    private async Task<FakeItPublicStateDto> MutateFakeItInternalAsync(
        Guid matchId, Action<ActiveMatchSession, FakeItGame> action, bool rescheduleTimer,
        Guid? hostCheckPlayerId, string? expectedPhase, int? expectedTimerVersion, CancellationToken ct)
    {
        var session = GetSession(matchId);
        FakeItPublicStateDto state;
        MatchOverviewDto? overview;
        PhaseTimerDto? timer = null;
        GrandRevealStateDto? reveal = null;
        bool shouldCompleteRoom = false;

        lock (session.SyncRoot)
        {
            if (expectedTimerVersion.HasValue && session.PhaseTimerVersion != expectedTimerVersion.Value)
                return MapFakeItState(session);

            EnsureHostIfSpecified(session, hostCheckPlayerId);
            EnsureMatchNotPaused(session);

            var game = GetFakeIt(session);
            var prevPhase = game.Phase;
            if (!string.IsNullOrWhiteSpace(expectedPhase) &&
                !string.Equals(game.Phase.ToString(), expectedPhase, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(((int)game.Phase).ToString(), expectedPhase, StringComparison.Ordinal) &&
                !string.Equals($"{game.CurrentQuestionIndex}:{(int)game.Phase}", expectedPhase, StringComparison.Ordinal))
            {
                throw new DomainException("مرحله قبلاً جلو رفته است.");
            }

            action(session, game);
            session.LastUpdatedUtc = DateTimeOffset.UtcNow;
            state = MapFakeItState(session);
            overview = SettleCurrentRoundIfCompleted(session, out shouldCompleteRoom);
            if (rescheduleTimer || game.Phase != prevPhase || overview is not null)
            {
                ScheduleTimerForCurrentState(session);
                timer = MapTimerDto(session);
                overview ??= MapMatchOverview(session);
            }
            if (session.GrandRevealPhase == GrandRevealPhase.RoleGuessing)
                reveal = MapGrandRevealState(session);
        }

        if (shouldCompleteRoom) await CompleteRoomInDbSafeAsync(session, ct);
        await _notifier.NotifyFakeItStateAsync(state, ct);
        if (overview is not null)
        {
            await _notifier.NotifyMatchUpdatedAsync(overview, ct);
            await BroadcastSocialStateAsync(session, ct);
            await BroadcastAllPermanentRolesAsync(session, ct);
        }
        if (reveal is not null) await _notifier.NotifyGrandRevealStateAsync(reveal, ct);
        if (timer is not null) await _notifier.NotifyTimerUpdatedAsync(timer, ct);
        return state;
    }

    private FakeItPrompt PickReplacementFakeItPrompt(ActiveMatchSession session)
    {
        var unused = _content.FakeItPromptBank.FirstOrDefault(p => !session.UsedFakeItPromptIds.Contains(p.PromptId));
        return unused ?? _content.FakeItPromptBank[Random.Shared.Next(_content.FakeItPromptBank.Count)];
    }

    public WhoWouldPublicStateDto GetWhoWouldState(Guid matchId, Guid? viewerPlayerId = null)
    {
        var session = GetSession(matchId);
        lock (session.SyncRoot)
        {
            if (viewerPlayerId.HasValue) EnsureParticipant(session, viewerPlayerId.Value);
            _ = GetWhoWould(session);
            return MapWhoWouldState(session);
        }
    }

    public Task<WhoWouldPublicStateDto> StartWhoWouldSelectionAsync(Guid matchId, Guid? requestingPlayerId = null, string? expectedPhase = null, CancellationToken ct = default) =>
        StartWhoWouldSelectionInternalAsync(matchId, requestingPlayerId, expectedPhase, null, ct);

    private Task<WhoWouldPublicStateDto> StartWhoWouldSelectionInternalAsync(Guid matchId, Guid? hostId, string? expectedPhase, int? expectedTimerVersion, CancellationToken ct) =>
        MutateWhoWouldInternalAsync(matchId, (session, game) =>
        {
            game.StartSelection();
            session.WhoWouldVotedPlayerIds.Clear();
        }, true, hostId, expectedPhase, expectedTimerVersion, ct);

    public Task<WhoWouldPublicStateDto> SubmitWhoWouldSelectionAsync(Guid matchId, Guid voterId, Guid targetPlayerId, CancellationToken ct = default) =>
        MutateWhoWouldInternalAsync(matchId, (session, game) =>
        {
            game.SubmitSelection(voterId, targetPlayerId);
            session.WhoWouldVotedPlayerIds.Add(voterId);

            // جلو رفتن خودکار به نتیجه سؤال وقتی همه بازیکنان حاضر انتخاب خود را ثبت کردند
            var activeIds = GetActivePlayerIds(session);
            if (activeIds.Count > 0 && activeIds.All(session.WhoWouldVotedPlayerIds.Contains))
            {
                game.ResolveCurrentQuestion();
            }
        }, false, null, null, null, ct);

    public Task<WhoWouldPublicStateDto> ResolveWhoWouldQuestionAsync(Guid matchId, Guid? requestingPlayerId = null, string? expectedPhase = null, CancellationToken ct = default) =>
        ResolveWhoWouldQuestionInternalAsync(matchId, requestingPlayerId, expectedPhase, null, ct);

    private Task<WhoWouldPublicStateDto> ResolveWhoWouldQuestionInternalAsync(Guid matchId, Guid? hostId, string? expectedPhase, int? expectedTimerVersion, CancellationToken ct) =>
        MutateWhoWouldInternalAsync(matchId, (_, game) =>
        {
            if (!game.ResolveCurrentQuestion())
                throw new DomainException("حداقل یک رأی برای محاسبه نتیجه لازم است.");
        }, true, hostId, expectedPhase, expectedTimerVersion, ct);

    public Task<WhoWouldPublicStateDto> AdvanceWhoWouldAsync(Guid matchId, Guid? requestingPlayerId = null, string? expectedPhase = null, CancellationToken ct = default) =>
        AdvanceWhoWouldInternalAsync(matchId, requestingPlayerId, expectedPhase, null, ct);

    private Task<WhoWouldPublicStateDto> AdvanceWhoWouldInternalAsync(Guid matchId, Guid? hostId, string? expectedPhase, int? expectedTimerVersion, CancellationToken ct) =>
        MutateWhoWouldInternalAsync(matchId, (session, game) =>
        {
            game.AdvanceToNextQuestionOrComplete();
            session.WhoWouldVotedPlayerIds.Clear();
        }, true, hostId, expectedPhase, expectedTimerVersion, ct);

    private Task<WhoWouldPublicStateDto> SkipWhoWouldQuestionInternalAsync(Guid matchId, int expectedTimerVersion, CancellationToken ct) =>
        MutateWhoWouldInternalAsync(matchId, (session, game) =>
        {
            game.SkipCurrentQuestion();
            session.WhoWouldVotedPlayerIds.Clear();
        }, true, null, null, expectedTimerVersion, ct);

    private async Task<WhoWouldPublicStateDto> MutateWhoWouldInternalAsync(
        Guid matchId, Action<ActiveMatchSession, WhoWouldGame> action, bool rescheduleTimer,
        Guid? hostCheckPlayerId, string? expectedPhase, int? expectedTimerVersion, CancellationToken ct)
    {
        var session = GetSession(matchId);
        WhoWouldPublicStateDto state;
        MatchOverviewDto? overview;
        PhaseTimerDto? timer = null;
        GrandRevealStateDto? reveal = null;
        bool shouldCompleteRoom = false;

        lock (session.SyncRoot)
        {
            if (expectedTimerVersion.HasValue && session.PhaseTimerVersion != expectedTimerVersion.Value)
                return MapWhoWouldState(session);

            EnsureHostIfSpecified(session, hostCheckPlayerId);
            EnsureMatchNotPaused(session);

            var game = GetWhoWould(session);
            var prevPhase = game.Phase;
            if (!string.IsNullOrWhiteSpace(expectedPhase) &&
                !string.Equals(game.Phase.ToString(), expectedPhase, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(((int)game.Phase).ToString(), expectedPhase, StringComparison.Ordinal) &&
                !string.Equals($"{game.CurrentQuestionIndex}:{(int)game.Phase}", expectedPhase, StringComparison.Ordinal))
            {
                throw new DomainException("مرحله قبلاً جلو رفته است.");
            }

            action(session, game);
            session.LastUpdatedUtc = DateTimeOffset.UtcNow;
            state = MapWhoWouldState(session);
            overview = SettleCurrentRoundIfCompleted(session, out shouldCompleteRoom);
            if (rescheduleTimer || game.Phase != prevPhase || overview is not null)
            {
                ScheduleTimerForCurrentState(session);
                timer = MapTimerDto(session);
                overview ??= MapMatchOverview(session);
            }
            if (session.GrandRevealPhase == GrandRevealPhase.RoleGuessing)
                reveal = MapGrandRevealState(session);
        }

        if (shouldCompleteRoom) await CompleteRoomInDbSafeAsync(session, ct);
        await _notifier.NotifyWhoWouldStateAsync(state, ct);
        if (overview is not null)
        {
            await _notifier.NotifyMatchUpdatedAsync(overview, ct);
            await BroadcastSocialStateAsync(session, ct);
            await BroadcastAllPermanentRolesAsync(session, ct);
        }
        if (reveal is not null) await _notifier.NotifyGrandRevealStateAsync(reveal, ct);
        if (timer is not null) await _notifier.NotifyTimerUpdatedAsync(timer, ct);
        return state;
    }

    private static List<Guid> GetActivePlayerIds(ActiveMatchSession session) =>
        session.Match.Players
            .Where(p => p.Status is MatchPlayerStatus.Active or MatchPlayerStatus.Jailed)
            .Select(p => p.PlayerId)
            .ToList();

    private static FindTheSpyGame GetFindTheSpy(ActiveMatchSession session) =>
        session.FindTheSpy ?? throw new DomainException("This match is not running Find the Spy.");
    private static FakeItGame GetFakeIt(ActiveMatchSession session) =>
        session.FakeIt ?? throw new DomainException("This match is not running Fake It.");
    private static WhoWouldGame GetWhoWould(ActiveMatchSession session) =>
        session.WhoWould ?? throw new DomainException("This match is not running Who Would?.");
}