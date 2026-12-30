using ChaosParty.Domain.Enums;
using ChaosParty.Domain.MiniGames.Arcade;
using ChaosParty.Domain.MiniGames.FakeIt;
using ChaosParty.Domain.MiniGames.FindTheSpy;
using ChaosParty.Domain.MiniGames.WhoWould;
using ChaosParty.Domain.Social;

namespace ChaosParty.Application.Matches;

public sealed partial class MatchSessionService
{
    private MatchReconnectSnapshotDto BuildReconnectSnapshot(ActiveMatchSession session, Guid playerId)
    {
        FindTheSpyPublicStateDto? ftsPub = null;
        FindTheSpyPrivateInfoDto? ftsPriv = null;
        FakeItPublicStateDto? fakePub = null;
        WhoWouldPublicStateDto? wwPub = null;
        ArcadePublicStateDto? arcPub = null;
        ArcadePrivateStateDto? arcPriv = null;

        if (session.ActiveMiniGame == ActiveMiniGameType.FindTheSpy && session.FindTheSpy is not null)
        {
            ftsPub = MapFindTheSpyState(session);
            var info = session.FindTheSpy.GetPrivateInfoFor(playerId);
            ftsPriv = new FindTheSpyPrivateInfoDto(session.MatchId, playerId, info.IsSpy, info.Category, info.SecretWord);
        }
        else if (session.ActiveMiniGame == ActiveMiniGameType.FakeIt && session.FakeIt is not null)
        {
            fakePub = MapFakeItState(session);
        }
        else if (session.ActiveMiniGame == ActiveMiniGameType.WhoWould && session.WhoWould is not null)
        {
            wwPub = MapWhoWouldState(session);
        }
        else if (session.ArcadeGame is not null)
        {
            arcPub = MapArcadePublicState(session, session.ArcadeGame);
            arcPriv = MapArcadePrivateState(session, session.ArcadeGame, playerId);
        }

        return new MatchReconnectSnapshotDto(
            MapMatchOverview(session),
            MapTimerDto(session),
            ftsPub, ftsPriv, fakePub, wwPub, arcPub, arcPriv,
            session.IsMultiRound ? MapSocialPublicState(session) : null,
            session.IsMultiRound ? MapSocialPrivateState(session, playerId) : null,
            session.PermanentRoles.ContainsKey(playerId) ? MapPermanentRolePrivate(session, playerId) : null,
            session.GrandRevealPhase != GrandRevealPhase.NotStarted ? MapGrandRevealState(session) : null,
            session.RoomChatMessages.TakeLast(30).ToList());
    }

    private static PhaseTimerDto MapTimerDto(ActiveMatchSession session) =>
        new(session.MatchId, session.RoomCode, session.AutoTimersEnabled, session.PhaseDeadlineUtc, session.PhaseDurationSeconds, session.PhaseTimerLabel, DateTimeOffset.UtcNow, session.StateVersion);

    private static MatchOverviewDto MapMatchOverview(ActiveMatchSession session)
    {
        var lastRound = session.LastSettledRoundNumber;
        var lastRoundCpByPlayer = lastRound > 0
            ? session.Match.ScoreLedger.Where(e => e.RoundNumber == lastRound).GroupBy(e => e.PlayerId).ToDictionary(g => g.Key, g => g.Sum(e => e.Amount))
            : new Dictionary<Guid, decimal>();

        var orderedPlayers = session.Match.GetFinalLeaderboard();
        var revealAllChars = session.GrandRevealPhase == GrandRevealPhase.Completed;
        var blind = session.CurrentTwist == ShowTwistType.BlindLeaderboard && session.Match.Status != MatchStatus.Completed;
        Guid? crownHolder = !blind && orderedPlayers.Count > 0 && orderedPlayers[0].TotalCp > 0 ? orderedPlayers[0].PlayerId : null;
        var (isChatAllowed, chatChannel, chatLabelFa, _) = GetChatAvailability(session);

        List<MatchPlayerScoreDto> leaderboard = blind
            ? orderedPlayers
                .OrderBy(p => p.DisplayName, StringComparer.Ordinal)
                .Select(p => new MatchPlayerScoreDto(
                    p.PlayerId, p.DisplayName, p.Status.ToString(),
                    0m, 0m, 0m, 0, 0, 0, false,
                    session.RoundHotTargetPlayerId == p.PlayerId, null))
                .ToList()
            : orderedPlayers
                .Select((p, idx) => new MatchPlayerScoreDto(
                    p.PlayerId, p.DisplayName, p.Status.ToString(),
                    Math.Round(p.TotalCp, 1),
                    Math.Round(lastRoundCpByPlayer.GetValueOrDefault(p.PlayerId, 0m), 1),
                    Math.Round(p.FinalRoundCp, 1),
                    p.FirstPlaceCount, p.CompletedMissionsCount, idx + 1,
                    crownHolder == p.PlayerId,
                    session.RoundHotTargetPlayerId == p.PlayerId,
                    revealAllChars && session.PermanentRoles.TryGetValue(p.PlayerId, out var r) ? r.Spec.CharacterKey : null))
                .ToList();

        return new MatchOverviewDto(
            session.MatchId, session.RoomId, session.RoomCode, session.HostPlayerId, session.IsMultiRound,
            session.Match.Status, session.Match.CurrentRoundNumber, session.Match.TotalRounds,
            session.Match.CurrentRoundType, session.ActiveMiniGame, session.CurrentTwist,
            PermanentSocialCatalog.GetTwistLabel(session.CurrentTwist),
            blind, crownHolder, session.RoundHotTargetPlayerId, session.GrandRevealPhase,
            session.RoundSchedule.ToList(), leaderboard, session.MatchEventFeed.Take(12).ToList(),
            isChatAllowed, chatChannel, chatLabelFa, session.StateVersion);
    }

    private static PermanentRolePrivateDto MapPermanentRolePrivate(ActiveMatchSession session, Guid playerId)
    {
        var role = session.PermanentRoles[playerId];
        var mission = session.PermanentMissions[playerId];
        var isBetweenRounds = session.Match.Status == MatchStatus.RoundResults;
        var usageRoundKey = isBetweenRounds ? session.Match.CurrentRoundNumber + 1 : session.Match.CurrentRoundNumber;

        string? nextGamePreview = null;
        if (role.Role == PermanentCharacterRole.WiseOwl && session.Match.CurrentRoundNumber < session.RoundSchedule.Count)
            nextGamePreview = GetMiniGameTitleFa(session.RoundSchedule[session.Match.CurrentRoundNumber]);

        return new PermanentRolePrivateDto(
            session.MatchId, playerId, role.Role, role.Spec.CharacterKey, role.Spec.CharacterNameFa,
            role.Spec.RoleTitleFa, role.Spec.PowerCode, role.Spec.PowerNameFa, role.Spec.PowerDescriptionFa,
            role.Spec.PassiveNameFa, role.Spec.PassiveDescriptionFa, role.UsesRemaining, role.Spec.MaxUses,
            role.CanUseInRound(usageRoundKey) && IsRoleUsableInCurrentStatus(session, role),
            role.Spec.RequiresTarget, role.Spec.CanTargetSelf, mission.MissionType, mission.Spec.TitleFa,
            mission.FormatDescription(), mission.Spec.RewardCp, nextGamePreview,
            session.PartyMonkeyFeverNextRound.Contains(playerId),
            session.RolePrivateIntel.GetValueOrDefault(playerId, []).ToList(),
            new Dictionary<Guid, PermanentCharacterRole>(session.PlayerKnownRoles.GetValueOrDefault(playerId, [])),
            session.StateVersion);
    }

    private static GrandRevealStateDto MapGrandRevealState(ActiveMatchSession session) =>
        new(session.MatchId, session.RoomCode, session.GrandRevealPhase, session.RoleGuesses.Keys.ToList(), session.GrandRevealResults.ToList(), session.StateVersion);

    private static ArcadePublicStateDto MapArcadePublicState(ActiveMatchSession session, IPartyArcadeGame game) =>
        new(session.MatchId, session.RoomCode, session.PlayerOrder.Select(id => new MatchPlayerInfoDto(id, session.PlayerNames[id])).ToList(), game.GetPublicSnapshot(), session.StateVersion);

    private static ArcadePrivateStateDto MapArcadePrivateState(ActiveMatchSession session, IPartyArcadeGame game, Guid playerId) =>
        new(session.MatchId, playerId, game.GetPrivateSnapshot(playerId), session.StateVersion);

    private static FindTheSpyPublicStateDto MapFindTheSpyState(ActiveMatchSession session)
    {
        var g = GetFindTheSpy(session);
        var isCompleted = g.Phase == FindTheSpyPhase.Completed;
        var players = g.TurnOrder.Select(id => new MatchPlayerInfoDto(id, session.PlayerNames[id])).ToList();

        return new FindTheSpyPublicStateDto(
            session.MatchId, session.RoomCode, g.Phase, g.Outcome, g.Category,
            g.CurrentClueRound, g.CurrentTurnPlayerId, players,
            g.Clues.ToList(), g.RunoffCandidates.ToList(),
            g.AccusedPlayerId, g.SpyGuessText,
            isCompleted ? g.SpyPlayerId : null,
            isCompleted ? g.SecretWord : null,
            isCompleted ? new Dictionary<Guid, decimal>(g.CpRewards) : new Dictionary<Guid, decimal>(),
            session.StateVersion);
    }

    private static FakeItPublicStateDto MapFakeItState(ActiveMatchSession session)
    {
        var g = GetFakeIt(session);
        var isRevealed = g.Phase is FakeItPhase.QuestionResult or FakeItPhase.Completed;
        var isCompleted = g.Phase == FakeItPhase.Completed;
        var players = session.PlayerOrder.Select(id => new MatchPlayerInfoDto(id, session.PlayerNames[id])).ToList();

        Dictionary<Guid, int>? voteCounts = isRevealed
            ? session.FakeItCurrentVotes.Values.GroupBy(id => id).ToDictionary(gr => gr.Key, gr => gr.Count())
            : null;

        var rawOptionsById = g.CurrentOptions.ToDictionary(o => o.OptionId);
        var orderedOptionIds = session.FakeItOptionOrders.TryGetValue(g.CurrentQuestionIndex, out var savedOrder)
            ? savedOrder.Where(rawOptionsById.ContainsKey).ToList()
            : g.CurrentOptions.Select(o => o.OptionId).ToList();

        var options = orderedOptionIds
            .Select(id => rawOptionsById[id])
            .Select(o => new FakeItOptionDto(
                o.OptionId, o.DisplayText, isRevealed ? o.IsReal : null,
                isRevealed ? o.AuthorIds.ToList() : [],
                voteCounts is not null ? voteCounts.GetValueOrDefault(o.OptionId, 0) : null))
            .ToList();

        return new FakeItPublicStateDto(
            session.MatchId, session.RoomCode, g.Phase, g.CurrentQuestionIndex, FakeItGame.TotalQuestions,
            g.CurrentPrompt.Category, g.CurrentPrompt.QuestionText,
            isRevealed ? g.CurrentPrompt.CorrectAnswer : null,
            session.FakeItNotice, players,
            session.FakeItSubmittedPlayerIds.ToList(), session.FakeItVotedPlayerIds.ToList(),
            options, new Dictionary<Guid, decimal>(g.TotalFp),
            isCompleted ? new Dictionary<Guid, decimal>(g.FinalCp) : new Dictionary<Guid, decimal>(),
            session.StateVersion);
    }

    private static WhoWouldPublicStateDto MapWhoWouldState(ActiveMatchSession session)
    {
        var g = GetWhoWould(session);
        var isCompleted = g.Phase == WhoWouldPhase.Completed;
        var players = session.PlayerOrder.Select(id => new MatchPlayerInfoDto(id, session.PlayerNames[id])).ToList();

        var results = g.QuestionResults
            .Select(r => new WhoWouldQuestionResultDto(
                r.QuestionIndex,
                r.QuestionIndex < session.WhoWouldQuestionTexts.Count ? session.WhoWouldQuestionTexts[r.QuestionIndex] : string.Empty,
                new Dictionary<Guid, int>(r.VoteCounts),
                r.SpotlightWinnerIds.ToList())).ToList();

        return new WhoWouldPublicStateDto(
            session.MatchId, session.RoomCode, g.Phase, g.CurrentQuestionIndex, WhoWouldGame.TotalQuestions,
            g.CurrentPrompt.Category, g.CurrentPrompt.QuestionText, players,
            session.WhoWouldVotedPlayerIds.ToList(), results,
            new Dictionary<Guid, decimal>(g.TotalWwp),
            isCompleted ? new Dictionary<Guid, decimal>(g.FinalCp) : new Dictionary<Guid, decimal>(),
            session.StateVersion);
    }

    private SocialPublicStateDto MapSocialPublicState(ActiveMatchSession session)
    {
        var round = session.Match.CurrentRoundNumber;
        if (!session.IsMultiRound)
            return new SocialPublicStateDto(session.MatchId, session.RoomCode, round, false, 0m, [], [], [], [], new Dictionary<Guid, int>(), null, [], session.StateVersion);

        var alliances = session.Social.Alliances
            .Where(a => a.RoundNumber == round)
            .Select(a => new SocialAllianceDto(a.Id, a.Name, a.MemberIds.ToList(), a.MemberIds.Select(id => session.PlayerNames.GetValueOrDefault(id, "بازیکن")).ToList()))
            .ToList();

        var betrayals = session.Social.Betrayals
            .OrderByDescending(b => b.RoundNumber)
            .Select(b => new SocialBetrayalDto(b.RoundNumber, b.BetrayerId, session.PlayerNames.GetValueOrDefault(b.BetrayerId, "بازیکن"), b.TargetId, session.PlayerNames.GetValueOrDefault(b.TargetId, "بازیکن"), b.RewardCp))
            .ToList();

        var publicMissions = session.Social.Missions
            .Where(m => m.RoundNumber == round && m.Type == MissionType.Public)
            .Select(m => new SocialPublicMissionDto(m.PlayerId, session.PlayerNames.GetValueOrDefault(m.PlayerId, "بازیکن"), session.MissionTitlesByCode.GetValueOrDefault(m.Code, m.Code), m.RewardCp + session.ChaosMissionBonusCp, m.Status))
            .ToList();

        var unusedCardCounts = session.PlayerOrder.ToDictionary(id => id, id => session.Social.Cards.Count(c => c.PlayerId == id && !c.IsUsed));

        ChaosVoteStateDto? chaosVoteDto = null;
        if (session.CurrentChaosVote is not null)
        {
            var cv = session.CurrentChaosVote;
            var labelMap = _content.ChaosVoteCatalog.ToDictionary(x => x.Code, x => x.Label);
            chaosVoteDto = new ChaosVoteStateDto(
                cv.RoundNumber, cv.IsResolved, cv.WinningOption,
                cv.WinningOption is not null ? labelMap.GetValueOrDefault(cv.WinningOption, cv.WinningOption) : null,
                cv.Options.Select(code => new ChaosVoteOptionDto(code, labelMap.GetValueOrDefault(code, code))).ToList(),
                session.ChaosVotedPlayerIds.ToList());
        }

        return new SocialPublicStateDto(
            session.MatchId, session.RoomCode, round, true, session.ChaosMissionBonusCp,
            alliances, betrayals, publicMissions, session.ShieldedPlayerIds.ToList(),
            unusedCardCounts, chaosVoteDto, session.SocialEventLog.ToList(),
            session.StateVersion);
    }

    private static SocialPrivateStateDto MapSocialPrivateState(ActiveMatchSession session, Guid playerId)
    {
        var round = session.Match.CurrentRoundNumber;
        var hasBetrayed = session.Social.Betrayals.Any(b => b.BetrayerId == playerId);
        var hasUsedCardThisRound = session.Social.Cards.Any(c => c.PlayerId == playerId && c.UsedInRound == round);
        var isJailed = session.Match.Players.FirstOrDefault(p => p.PlayerId == playerId)?.Status == MatchPlayerStatus.Jailed;

        var cards = session.Social.Cards
            .Where(c => c.PlayerId == playerId)
            .Select(c => new SocialCardDto(c.CardId, c.CardType, CardDisplayName(c.CardType), CardDescription(c.CardType), c.AcquiredRound, c.IsUsed, c.UsedInRound))
            .ToList();

        var insights = session.PrivateInsights.TryGetValue(playerId, out var list) ? list.ToList() : [];
        return new SocialPrivateStateDto(session.MatchId, playerId, hasBetrayed, hasUsedCardThisRound, isJailed, null, null, cards, insights, session.StateVersion);
    }

    public static string GetMiniGameTitleFa(ActiveMiniGameType type) => type switch
    {
        ActiveMiniGameType.FindTheSpy => "🕵️ جاسوس کیه؟ (Find the Spy)",
        ActiveMiniGameType.FakeIt => "🎭 بلوف بساز (Fake It)",
        ActiveMiniGameType.WhoWould => "👉 کی بیشتر؟ (Who Would?)",
        ActiveMiniGameType.SplitOrSteal => "🤝 دوراهی طمع (Split or Steal)",
        ActiveMiniGameType.HotPotato => "💣 بمب ساعتی (Hot Potato)",
        ActiveMiniGameType.BlindAuction => "🔨 حراج آشوب (Blind Auction)",
        ActiveMiniGameType.SheriffAndSmuggler => "🤠 کلانتر و قاچاقچی",
        ActiveMiniGameType.MinorityRule => "⚖️ تله اکثریت (Minority Rule)",
        ActiveMiniGameType.ChaosCourt => "👨‍⚖️ دادگاه پارتی (Chaos Court)",
        ActiveMiniGameType.HeistCrew => "🏦 سرقت بانکی (Heist Crew)",
        ActiveMiniGameType.MexicanStandoff => "🔫 نشانه‌گیری نهایی",
        ActiveMiniGameType.PiratesSplit => "🏴‍☠️ تقسیم غنیمت (Pirate's Split)",
        ActiveMiniGameType.MysterySwap => "🎁 تعویض مرموز (Mystery Swap)",
        ActiveMiniGameType.PoisonedChalice => "🍷 جام زهر (Poisoned Chalice)",
        ActiveMiniGameType.OverloadedElevator => "🛗 آسانسور سقوط",
        _ => type.ToString()
    };

    private static string CardDisplayName(PowerCardType type) => type switch
    {
        PowerCardType.Shield => "سپر (Shield)",
        PowerCardType.VoteSwap => "ارتقای رتبه (VoteSwap)",
        PowerCardType.SpyGlass => "ذره‌بین (SpyGlass)",
        PowerCardType.Steal => "سرقت (Steal)",
        _ => type.ToString()
    };

    private static string CardDescription(PowerCardType type) => type switch
    {
        PowerCardType.Shield => "خنثی کردن خیانت یا دزدی علیه شما در این راند.",
        PowerCardType.VoteSwap => "در پایان راند امتیازت را تا یک پله بالاتر (+۱۵ تا ۲۵ CP) ارتقا می‌دهد.",
        PowerCardType.SpyGlass => "افشای محرمانه شخصیت بازیکن انتخابی.",
        PowerCardType.Steal => "در پایان راند تا ۱۵ CP از هدف انتخابی (یا نفر اول راند) می‌دزدد!",
        _ => string.Empty
    };
}