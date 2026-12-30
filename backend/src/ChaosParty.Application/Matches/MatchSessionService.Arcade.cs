using ChaosParty.Domain.Exceptions;
using ChaosParty.Domain.MiniGames.Arcade;
using ChaosParty.Domain.MiniGames.FakeIt;
using ChaosParty.Domain.MiniGames.FindTheSpy;
using ChaosParty.Domain.MiniGames.WhoWould;
using ChaosParty.Domain.Social;

namespace ChaosParty.Application.Matches;

public sealed partial class MatchSessionService
{
    public (ArcadePublicStateDto PublicState, ArcadePrivateStateDto PrivateState) GetArcadeStateForPlayer(Guid matchId, Guid playerId)
    {
        var session = GetSession(matchId);
        lock (session.SyncRoot)
        {
            EnsureParticipant(session, playerId);
            var game = GetArcade(session);
            return (MapArcadePublicState(session, game), MapArcadePrivateState(session, game, playerId));
        }
    }

    public async Task<ArcadePublicStateDto> SubmitArcadeActionAsync(Guid matchId, ArcadeActionInput input, CancellationToken ct = default)
    {
        var session = GetSession(matchId);
        ArcadePublicStateDto pub;
        List<ArcadePrivateStateDto> privs;
        MatchOverviewDto? overview;
        PhaseTimerDto? timer = null;
        GrandRevealStateDto? reveal = null;
        bool shouldCompleteRoom = false;

        lock (session.SyncRoot)
        {
            EnsureParticipant(session, input.PlayerId);
            EnsureMatchNotPaused(session);

            var game = GetArcade(session);
            var prevSnap = game.GetPublicSnapshot();
            var prevPhase = prevSnap.PhaseCode;
            var prevSub = prevSnap.SubRound;

            game.SubmitAction(input);
            session.LastUpdatedUtc = DateTimeOffset.UtcNow;

            var snap = game.GetPublicSnapshot();
            pub = MapArcadePublicState(session, game);
            privs = session.PlayerOrder.Select(id => MapArcadePrivateState(session, game, id)).ToList();
            overview = SettleCurrentRoundIfCompleted(session, out shouldCompleteRoom);

            if (snap.PhaseCode != prevPhase || snap.SubRound != prevSub || overview is not null)
            {
                ScheduleTimerForCurrentState(session);
                timer = MapTimerDto(session);
                overview ??= MapMatchOverview(session);
            }
            if (session.GrandRevealPhase == GrandRevealPhase.RoleGuessing)
                reveal = MapGrandRevealState(session);
        }

        if (shouldCompleteRoom) await CompleteRoomInDbSafeAsync(session, ct);
        await _notifier.NotifyArcadePublicStateAsync(pub, ct);
        foreach (var p in privs) await _notifier.NotifyArcadePrivateStateAsync(p, ct);
        if (overview is not null)
        {
            await _notifier.NotifyMatchUpdatedAsync(overview, ct);
            await BroadcastSocialStateAsync(session, ct);
            await BroadcastAllPermanentRolesAsync(session, ct);
        }
        if (reveal is not null) await _notifier.NotifyGrandRevealStateAsync(reveal, ct);
        if (timer is not null) await _notifier.NotifyTimerUpdatedAsync(timer, ct);
        return pub;
    }

    public Task<ArcadePublicStateDto> AdvanceArcadeAsync(Guid matchId, Guid? requestingPlayerId = null, string? expectedPhase = null, CancellationToken ct = default) =>
        AdvanceArcadeInternalAsync(matchId, requestingPlayerId, expectedPhase, null, ct);

    private async Task<ArcadePublicStateDto> AdvanceArcadeInternalAsync(Guid matchId, Guid? requestingPlayerId, string? expectedPhase, int? expectedTimerVersion, CancellationToken ct)
    {
        var session = GetSession(matchId);
        ArcadePublicStateDto pub;
        List<ArcadePrivateStateDto> privs;
        MatchOverviewDto overview;
        PhaseTimerDto timer;
        GrandRevealStateDto? reveal = null;
        bool shouldCompleteRoom = false;

        lock (session.SyncRoot)
        {
            if (expectedTimerVersion.HasValue && session.PhaseTimerVersion != expectedTimerVersion.Value)
                return MapArcadePublicState(session, GetArcade(session));

            EnsureHostIfSpecified(session, requestingPlayerId);
            EnsureMatchNotPaused(session);

            var game = GetArcade(session);
            var currentSnap = game.GetPublicSnapshot();
            if (!string.IsNullOrWhiteSpace(expectedPhase))
            {
                var currentKey = $"{currentSnap.SubRound}:{currentSnap.PhaseCode}";
                if (!string.Equals(currentSnap.PhaseCode, expectedPhase, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(currentKey, expectedPhase, StringComparison.OrdinalIgnoreCase))
                {
                    throw new DomainException("مرحله قبلاً جلو رفته است.");
                }
            }

            if (expectedTimerVersion.HasValue) game.ForceTimeoutAdvance();
            else game.AdvanceByHost();

            session.LastUpdatedUtc = DateTimeOffset.UtcNow;
            pub = MapArcadePublicState(session, game);
            privs = session.PlayerOrder.Select(id => MapArcadePrivateState(session, game, id)).ToList();
            overview = SettleCurrentRoundIfCompleted(session, out shouldCompleteRoom) ?? MapMatchOverview(session);
            ScheduleTimerForCurrentState(session);
            timer = MapTimerDto(session);

            if (session.GrandRevealPhase == GrandRevealPhase.RoleGuessing)
                reveal = MapGrandRevealState(session);
        }

        if (shouldCompleteRoom) await CompleteRoomInDbSafeAsync(session, ct);
        await _notifier.NotifyArcadePublicStateAsync(pub, ct);
        foreach (var p in privs) await _notifier.NotifyArcadePrivateStateAsync(p, ct);
        await _notifier.NotifyMatchUpdatedAsync(overview, ct);
        await BroadcastSocialStateAsync(session, ct);
        await BroadcastAllPermanentRolesAsync(session, ct);
        if (reveal is not null) await _notifier.NotifyGrandRevealStateAsync(reveal, ct);
        await _notifier.NotifyTimerUpdatedAsync(timer, ct);
        return pub;
    }

    private RoundBroadcastPayload InitializeRoundMiniGame(ActiveMatchSession session, ActiveMiniGameType miniGame)
    {
        var roundSeed = unchecked(session.Match.Seed + session.Match.CurrentRoundNumber * 997);
        var rng = new Random(roundSeed);

        session.FindTheSpy = null;
        session.FakeIt = null;
        session.WhoWould = null;
        session.ArcadeGame = null;
        session.ResetMiniGameHelpers();
        session.ActiveMiniGame = miniGame;

        switch (miniGame)
        {
            case ActiveMiniGameType.FindTheSpy:
            {
                var turnOrder = session.PlayerOrder.OrderBy(_ => rng.Next()).ToList();
                var spyId = turnOrder[rng.Next(turnOrder.Count)];
                var (secretWord, category) = _content.SpyWordBank[rng.Next(_content.SpyWordBank.Count)];
                var game = FindTheSpyGame.Create(turnOrder, spyId, secretWord, category);
                session.FindTheSpy = game;
                var privateInfos = turnOrder.Select(id =>
                {
                    var info = game.GetPrivateInfoFor(id);
                    return new FindTheSpyPrivateInfoDto(session.MatchId, id, info.IsSpy, info.Category, info.SecretWord);
                }).ToList();
                return new RoundBroadcastPayload(FindTheSpyState: MapFindTheSpyState(session), FindTheSpyPrivates: privateInfos);
            }
            case ActiveMiniGameType.FakeIt:
            {
                var prompts = SelectPrompts(_content.FakeItPromptBank, p => p.PromptId, session.UsedFakeItPromptIds, FakeItGame.TotalQuestions, rng);
                foreach (var p in prompts) session.UsedFakeItPromptIds.Add(p.PromptId);
                session.FakeIt = FakeItGame.Create(session.PlayerOrder, prompts);
                return new RoundBroadcastPayload(FakeItState: MapFakeItState(session));
            }
            case ActiveMiniGameType.WhoWould:
            {
                var prompts = SelectPrompts(_content.WhoWouldPromptBank, p => p.PromptId, session.UsedWhoWouldPromptIds, WhoWouldGame.TotalQuestions, rng);
                foreach (var p in prompts) session.UsedWhoWouldPromptIds.Add(p.PromptId);
                session.WhoWouldQuestionTexts.AddRange(prompts.Select(p => p.QuestionText));
                session.WhoWould = WhoWouldGame.Create(session.PlayerOrder, prompts);
                return new RoundBroadcastPayload(WhoWouldState: MapWhoWouldState(session));
            }
            default:
            {
                IPartyArcadeGame arcade = miniGame switch
                {
                    ActiveMiniGameType.SplitOrSteal => new SplitOrStealGame(session.PlayerOrder, session.PlayerNames, roundSeed),
                    ActiveMiniGameType.HotPotato => new HotPotatoGame(session.PlayerOrder, session.PlayerNames, roundSeed),
                    ActiveMiniGameType.BlindAuction => new BlindAuctionGame(session.PlayerOrder, session.PlayerNames, roundSeed),
                    ActiveMiniGameType.SheriffAndSmuggler => new SheriffAndSmugglerGame(session.PlayerOrder, session.PlayerNames, roundSeed),
                    ActiveMiniGameType.MinorityRule => new MinorityRuleGame(session.PlayerOrder, session.PlayerNames, _content.MinorityPromptBank.OrderBy(_ => rng.Next()).Take(3).ToList()),
                    ActiveMiniGameType.ChaosCourt => new ChaosCourtGame(session.PlayerOrder, session.PlayerNames, _content.ChaosCourtCaseBank.OrderBy(_ => rng.Next()).Take(2).ToList(), roundSeed),
                    ActiveMiniGameType.HeistCrew => new HeistCrewGame(session.PlayerOrder, session.PlayerNames, roundSeed),
                    ActiveMiniGameType.MexicanStandoff => new MexicanStandoffGame(session.PlayerOrder, session.PlayerNames),
                    ActiveMiniGameType.PiratesSplit => new PiratesSplitGame(session.PlayerOrder, session.PlayerNames, roundSeed),
                    ActiveMiniGameType.MysterySwap => new MysterySwapGame(session.PlayerOrder, session.PlayerNames, roundSeed),
                    ActiveMiniGameType.PoisonedChalice => new PoisonedChaliceGame(session.PlayerOrder, session.PlayerNames, roundSeed),
                    ActiveMiniGameType.OverloadedElevator => new OverloadedElevatorGame(session.PlayerOrder, session.PlayerNames),
                    _ => throw new DomainException("Invalid mini-game selected.")
                };
                session.ArcadeGame = arcade;
                var privs = session.PlayerOrder.Select(id => MapArcadePrivateState(session, arcade, id)).ToList();
                return new RoundBroadcastPayload(ArcadePublic: MapArcadePublicState(session, arcade), ArcadePrivates: privs);
            }
        }
    }

    private static IPartyArcadeGame GetArcade(ActiveMatchSession session) =>
        session.ArcadeGame ?? throw new DomainException("This match is not currently running an arcade mini-game.");
}
