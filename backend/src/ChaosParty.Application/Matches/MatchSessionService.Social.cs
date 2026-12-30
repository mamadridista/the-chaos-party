using ChaosParty.Domain.Enums;
using ChaosParty.Domain.Exceptions;
using ChaosParty.Domain.Social;

namespace ChaosParty.Application.Matches;

public sealed partial class MatchSessionService
{
    public (SocialPublicStateDto PublicState, SocialPrivateStateDto PrivateState) GetSocialStateForPlayer(Guid matchId, Guid playerId)
    {
        var session = GetSession(matchId);
        lock (session.SyncRoot)
        {
            EnsureParticipant(session, playerId);
            return (MapSocialPublicState(session), MapSocialPrivateState(session, playerId));
        }
    }

    public async Task<SocialPublicStateDto> UseRoleAbilityAsync(Guid matchId, Guid playerId, CancellationToken ct = default)
    {
        var session = GetSession(matchId);
        var now = DateTimeOffset.UtcNow;
        var shouldUpdateOverview = false;

        lock (session.SyncRoot)
        {
            EnsureParticipant(session, playerId);
            EnsureMatchNotPaused(session);
            EnsureMultiRoundSocialActive(session);

            var round = session.Match.CurrentRoundNumber;
            var role = session.Social.Roles.FirstOrDefault(r => r.RoundNumber == round && r.PlayerId == playerId && !r.IsExpired)
                ?? throw new DomainException("نقش کمکی در نسخه جدید با نقش دائمی شخصیت جایگزین شده است.");

            role.MarkAbilityUsed();
            var actorName = session.PlayerNames.GetValueOrDefault(playerId, "بازیکن");

            switch (role.RoleType)
            {
                case TemporaryRoleType.Trickster:
                    session.Match.ApplyBonusCp(playerId, RoleAbilityBonusCp, "ROLE_TRICKSTER", now);
                    shouldUpdateOverview = true;
                    AddSocialLog(session, $"🎭 {actorName} قدرت حقه‌باز را فعال کرد (+{RoleAbilityBonusCp} CP).");
                    break;
                case TemporaryRoleType.Guardian:
                    session.ShieldedPlayerIds.Add(playerId);
                    AddSocialLog(session, $"🛡️ {actorName} سپر کمکی راند را فعال کرد.");
                    break;
                case TemporaryRoleType.FortuneTeller:
                    AddPrivateInsight(session, playerId, BuildOpponentInsight(session, playerId, null, "پیشگویی"));
                    AddSocialLog(session, $"🔮 {actorName} از پیشگویی استفاده کرد.");
                    break;
                case TemporaryRoleType.Thief:
                    session.Match.ApplyBonusCp(playerId, RoleAbilityBonusCp, "ROLE_THIEF", now);
                    shouldUpdateOverview = true;
                    AddSocialLog(session, $"🗝️ {actorName} غنیمت کمکی گرفت (+{RoleAbilityBonusCp} CP).");
                    break;
            }
            session.LastUpdatedUtc = now;
        }
        return await PublishSocialChangeAsync(session, shouldUpdateOverview, ct);
    }

    public async Task<SocialPublicStateDto> CompleteMissionAsync(Guid matchId, Guid targetPlayerId, Guid? requestingPlayerId = null, CancellationToken ct = default)
    {
        var session = GetSession(matchId);
        var now = DateTimeOffset.UtcNow;

        lock (session.SyncRoot)
        {
            EnsureParticipant(session, targetPlayerId);
            EnsureMatchNotPaused(session);
            EnsureMultiRoundSocialActive(session);

            if (requestingPlayerId.HasValue && requestingPlayerId.Value != session.HostPlayerId)
                throw new DomainException("مأموریت‌های اصلی به‌صورت خودکار توسط سرور در پایان مسابقه بررسی می‌شوند و مأموریت فرعی فقط با تأیید میزبان ثبت می‌شود.");

            var round = session.Match.CurrentRoundNumber;
            var mission = session.Social.Missions.FirstOrDefault(m => m.RoundNumber == round && m.PlayerId == targetPlayerId)
                ?? throw new DomainException("مأموریت فرعی برای این راند فعال نیست.");

            mission.Complete();
            var reward = mission.RewardCp + session.ChaosMissionBonusCp;
            session.Match.ApplyBonusCp(targetPlayerId, reward, $"MISSION_{mission.Code}", now, completedMission: true);
            session.LastUpdatedUtc = now;
            AddSocialLog(session, $"🎯 {session.PlayerNames.GetValueOrDefault(targetPlayerId, "بازیکن")} چالش فرعی را با تأیید میزبان تکمیل کرد (+{reward} CP).");
        }
        return await PublishSocialChangeAsync(session, includeOverview: true, ct);
    }

    public async Task<SocialPublicStateDto> ExecuteBetrayalAsync(Guid matchId, Guid betrayerId, Guid targetId, CancellationToken ct = default)
    {
        var session = GetSession(matchId);
        var now = DateTimeOffset.UtcNow;
        var shouldUpdateOverview = false;

        lock (session.SyncRoot)
        {
            EnsureParticipant(session, betrayerId);
            EnsureParticipant(session, targetId);
            EnsureMatchNotPaused(session);
            EnsureMultiRoundSocialActive(session);

            if (session.Match.Status is not (MatchStatus.RoundActive or MatchStatus.FinalActive))
                throw new DomainException("خیانت رسمی فقط در طول یک راند فعال امکان‌پذیر است.");

            var round = session.Match.CurrentRoundNumber;
            if (betrayerId == targetId) throw new DomainException("بازیکن نمی‌تواند به خودش خیانت کند.");
            if (session.Social.Betrayals.Any(b => b.BetrayerId == betrayerId))
                throw new DomainException("هر بازیکن در کل مسابقه فقط یک بار مجاز به خیانت رسمی است.");

            var alliance = session.Social.Alliances.FirstOrDefault(a =>
                a.RoundNumber == round && a.MemberIds.Contains(betrayerId) && a.MemberIds.Contains(targetId))
                ?? throw new DomainException("هدف خیانت باید در اتحاد فعال همین راند باشد.");

            var betrayerName = session.PlayerNames.GetValueOrDefault(betrayerId, "بازیکن");
            var targetName = session.PlayerNames.GetValueOrDefault(targetId, "بازیکن");

            if (session.ShieldedPlayerIds.Remove(targetId) || session.RoundShieldByGuardian.ContainsKey(targetId))
            {
                AddSocialLog(session, $"🛡️ خیانت {betrayerName} علیه {targetName} توسط سپر دفاعی خنثی شد!");
                AddPrivateInsight(session, betrayerId, $"سپر دفاعی {targetName} خیانتت را خنثی کرد؛ فرصت خیانتت حفظ شد.");
            }
            else
            {
                var record = session.Social.ExecuteBetrayal(round, betrayerId, targetId);
                session.Match.ApplyBonusCp(betrayerId, record.RewardCp, "BETRAYAL", now);
                session.HostileTargetedCounts[targetId] = session.HostileTargetedCounts.GetValueOrDefault(targetId) + 1;
                shouldUpdateOverview = true;
                AddSocialLog(session, $"🗡️ خیانت رسمی! {betrayerName} در {alliance.Name} به {targetName} خیانت کرد (+{record.RewardCp} CP؛ هدف در پایان راند ۱۵ CP از دست می‌دهد).");
            }
            session.LastUpdatedUtc = now;
        }
        return await PublishSocialChangeAsync(session, shouldUpdateOverview, ct);
    }

    public async Task<SocialPublicStateDto> UseCardAsync(Guid matchId, Guid playerId, Guid cardId, Guid? targetPlayerId, CancellationToken ct = default)
    {
        var session = GetSession(matchId);
        var now = DateTimeOffset.UtcNow;
        var shouldBroadcastRoleUpdate = false;

        lock (session.SyncRoot)
        {
            EnsureParticipant(session, playerId);
            EnsureMatchNotPaused(session);
            EnsureMultiRoundSocialActive(session);

            if (session.Match.Status is not (MatchStatus.RoundActive or MatchStatus.FinalActive))
                throw new DomainException("کارت‌های قدرت فقط در طول یک راند فعال قابل استفاده هستند.");

            if (targetPlayerId.HasValue) EnsureParticipant(session, targetPlayerId.Value);

            var round = session.Match.CurrentRoundNumber;
            var matchPlayer = session.Match.Players.FirstOrDefault(p => p.PlayerId == playerId)
                ?? throw new DomainException("بازیکن در این مسابقه یافت نشد.");
            var card = session.Social.Cards.FirstOrDefault(c => c.CardId == cardId && c.PlayerId == playerId)
                ?? throw new DomainException("کارت قدرت یافت نشد.");

            session.Social.UseCard(playerId, cardId, round, isPlayerJailed: matchPlayer.Status == MatchPlayerStatus.Jailed);
            var actorName = session.PlayerNames.GetValueOrDefault(playerId, "بازیکن");

            switch (card.CardType)
            {
                case PowerCardType.Shield:
                    session.ShieldedPlayerIds.Add(playerId);
                    AddSocialLog(session, $"🛡️ {actorName} کارت سپر را فعال کرد.");
                    break;
                case PowerCardType.VoteSwap:
                    session.RoundVoteSwapBoostPlayers.Add(playerId);
                    AddSocialLog(session, $"🔄 {actorName} کارت ارتقای رتبه (VoteSwap) را برای پایان این راند فعال کرد!");
                    break;
                case PowerCardType.SpyGlass:
                    var insight = BuildOpponentInsight(session, playerId, targetPlayerId, "ذره‌بین", recordKnownRole: true);
                    AddPrivateInsight(session, playerId, insight);
                    AddSocialLog(session, $"🔎 {actorName} کارت ذره‌بین را استفاده کرد.");
                    shouldBroadcastRoleUpdate = true;
                    break;
                case PowerCardType.Steal:
                    session.RoundStealCardTargets[playerId] = targetPlayerId == playerId ? null : targetPlayerId;
                    AddSocialLog(session, $"💰 {actorName} کارت سرقت را برای پایان این راند آماده کرد (تا ۱۵ CP از هدف/صدرنشین)!");
                    break;
            }
            session.LastUpdatedUtc = now;
        }

        var result = await PublishSocialChangeAsync(session, includeOverview: false, ct);
        if (shouldBroadcastRoleUpdate && session.PermanentRoles.ContainsKey(playerId))
        {
            PermanentRolePrivateDto roleDto;
            lock (session.SyncRoot) { roleDto = MapPermanentRolePrivate(session, playerId); }
            await _notifier.NotifyRolePrivateStateAsync(roleDto, ct);
        }
        return result;
    }

    public async Task<SocialPublicStateDto> CastChaosVoteAsync(Guid matchId, Guid voterId, string optionCode, CancellationToken ct = default)
    {
        var session = GetSession(matchId);
        lock (session.SyncRoot)
        {
            EnsureParticipant(session, voterId);
            EnsureMatchNotPaused(session);
            EnsureMultiRoundSocialActive(session);
            if (session.CurrentChaosVote is null)
                throw new DomainException("در حال حاضر رأی‌گیری آشوب فعالی وجود ندارد.");
            session.CurrentChaosVote.CastVote(voterId, optionCode);
            session.ChaosVotedPlayerIds.Add(voterId);
            session.LastUpdatedUtc = DateTimeOffset.UtcNow;
        }
        return await PublishSocialChangeAsync(session, includeOverview: false, ct);
    }

    public async Task<SocialPublicStateDto> ResolveChaosVoteAsync(Guid matchId, Guid? requestingPlayerId = null, CancellationToken ct = default)
    {
        var session = GetSession(matchId);
        var now = DateTimeOffset.UtcNow;
        var shouldUpdateOverview = false;

        lock (session.SyncRoot)
        {
            EnsureHostIfSpecified(session, requestingPlayerId);
            EnsureMatchNotPaused(session);
            EnsureMultiRoundSocialActive(session);
            if (session.CurrentChaosVote is null)
                throw new DomainException("در حال حاضر رأی‌گیری آشوب فعالی وجود ندارد.");

            var round = session.Match.CurrentRoundNumber;
            var seed = unchecked(session.Match.Seed + round * 131);
            var winningCode = session.CurrentChaosVote.Resolve(seed);
            var rng = new Random(seed);

            switch (winningCode)
            {
                case "CARD_DROP":
                    {
                        var granted = 0;
                        foreach (var pid in session.PlayerOrder)
                        {
                            var activeCount = session.Social.Cards.Count(c => c.PlayerId == pid && !c.IsUsed);
                            if (activeCount < SocialMatchEngine.MaxHandSize)
                            {
                                session.Social.GrantCard(pid, AllCardTypes[rng.Next(AllCardTypes.Length)], round);
                                granted++;
                            }
                        }
                        AddSocialLog(session, $"🌪️ نتیجه رأی آشوب: اهدای کارت قدرت ({granted} بازیکن دریافت کردند).");
                        break;
                    }
                case "CATCHUP_BONUS":
                    {
                        var orderedAsc = session.Match.Players
                            .Where(p => p.Status != MatchPlayerStatus.Withdrawn)
                            .OrderBy(p => p.TotalCp).ThenBy(p => p.PlayerId).ToList();
                        var winners = orderedAsc.Take(Math.Max(1, orderedAsc.Count / 2)).ToList();
                        foreach (var w in winners) session.Match.ApplyBonusCp(w.PlayerId, ChaosCatchupBonusCp, "CHAOS_CATCHUP", now);
                        shouldUpdateOverview = true;
                        AddSocialLog(session, $"🌪️ نتیجه رأی آشوب: کمک‌امتیاز +{ChaosCatchupBonusCp} CP برای نیمه پایین جدول!");
                        break;
                    }
                case "UNDERDOG_DOUBLE":
                case "GOLDEN_MISSIONS":
                    session.UnderdogDoubleNextRound = true;
                    AddSocialLog(session, "🌪️ نتیجه رأی آشوب: امتیاز نفر آخر جدول در راند بعد ۲ برابر می‌شود! (۲×)");
                    break;
                case "CHAOS_BONUS":
                    {
                        var luckyId = session.PlayerOrder[rng.Next(session.PlayerOrder.Count)];
                        session.Match.ApplyBonusCp(luckyId, ChaosRandomBonusCp, "CHAOS_RANDOM_BONUS", now);
                        shouldUpdateOverview = true;
                        AddSocialLog(session, $"🌪️ نتیجه رأی آشوب: {session.PlayerNames[luckyId]} برنده +{ChaosRandomBonusCp} CP شد!");
                        break;
                    }
            }
            session.LastUpdatedUtc = now;
        }
        return await PublishSocialChangeAsync(session, shouldUpdateOverview, ct);
    }

    private void InitializeSocialForRound(ActiveMatchSession session)
    {
        if (!session.IsMultiRound || session.PlayerOrder.Count is < 4 or > 10) return;

        var round = session.Match.CurrentRoundNumber;
        var rng = new Random(unchecked(session.Match.Seed + round * 353));

        session.ShieldedPlayerIds.Clear();
        session.CurrentChaosVote = null;
        session.ChaosVotedPlayerIds.Clear();
        session.ChaosMissionBonusCp = session.NextRoundMissionBonusCp;
        session.NextRoundMissionBonusCp = 0m;
        session.UnderdogDoubleActiveThisRound = session.UnderdogDoubleNextRound;
        session.UnderdogDoubleNextRound = false;

        var activePlayerCp = session.Match.Players
            .Where(p => p.Status != MatchPlayerStatus.Withdrawn)
            .ToDictionary(p => p.PlayerId, p => p.TotalCp);

        if (activePlayerCp.Count is >= 4 and <= 10)
            session.Social.CreateRoundAlliances(round, activePlayerCp);

        if (round % 2 == 1)
        {
            foreach (var pid in session.PlayerOrder)
            {
                var unused = session.Social.Cards.Count(c => c.PlayerId == pid && !c.IsUsed);
                if (unused < SocialMatchEngine.MaxHandSize)
                    session.Social.GrantCard(pid, AllCardTypes[rng.Next(AllCardTypes.Length)], round);
            }
        }
    }

    private void PrepareChaosVoteForResults(ActiveMatchSession session)
    {
        if (!session.IsMultiRound) return;
        var round = session.Match.CurrentRoundNumber;
        if (session.CurrentChaosVote is not null && session.CurrentChaosVote.RoundNumber == round) return;
        var eligible = session.Match.Players.Where(p => p.Status != MatchPlayerStatus.Withdrawn).Select(p => p.PlayerId).ToList();
        session.ChaosVotedPlayerIds.Clear();
        session.CurrentChaosVote = new ChaosVoteSession(round, eligible, _content.ChaosVoteCatalog.Select(c => c.Code).ToList());
    }

    private static void EnsureMultiRoundSocialActive(ActiveMatchSession session)
    {
        if (!session.IsMultiRound)
            throw new DomainException("این قابلیت فقط در حالت مسابقه چندرانده فعال است.");
    }

    private async Task<SocialPublicStateDto> PublishSocialChangeAsync(ActiveMatchSession session, bool includeOverview, CancellationToken ct)
    {
        SocialPublicStateDto publicState;
        List<SocialPrivateStateDto> privateStates;
        MatchOverviewDto? overview = null;

        lock (session.SyncRoot)
        {
            publicState = MapSocialPublicState(session);
            privateStates = session.PlayerOrder.Select(id => MapSocialPrivateState(session, id)).ToList();
            if (includeOverview) overview = MapMatchOverview(session);
        }

        await _notifier.NotifySocialPublicStateAsync(publicState, ct);
        foreach (var priv in privateStates) await _notifier.NotifySocialPrivateStateAsync(priv, ct);
        if (overview is not null) await _notifier.NotifyMatchUpdatedAsync(overview, ct);
        return publicState;
    }

    private async Task BroadcastSocialStateAsync(ActiveMatchSession session, CancellationToken ct)
    {
        SocialPublicStateDto publicState;
        List<SocialPrivateStateDto> privateStates;
        lock (session.SyncRoot)
        {
            if (!session.IsMultiRound) return;
            publicState = MapSocialPublicState(session);
            privateStates = session.PlayerOrder.Select(id => MapSocialPrivateState(session, id)).ToList();
        }
        await _notifier.NotifySocialPublicStateAsync(publicState, ct);
        foreach (var priv in privateStates) await _notifier.NotifySocialPrivateStateAsync(priv, ct);
    }

    private static string BuildOpponentInsight(ActiveMatchSession session, Guid viewerId, Guid? preferredTargetId, string sourceLabel, bool recordKnownRole = false)
    {
        var targetId = preferredTargetId.HasValue && preferredTargetId.Value != viewerId && session.PlayerNames.ContainsKey(preferredTargetId.Value)
            ? preferredTargetId.Value
            : session.PlayerOrder.Where(id => id != viewerId).OrderBy(_ => Random.Shared.Next()).FirstOrDefault();

        if (targetId == Guid.Empty) return $"[{sourceLabel}] حریفی یافت نشد.";
        var targetName = session.PlayerNames[targetId];
        var roleName = "نامشخص";
        if (session.PermanentRoles.TryGetValue(targetId, out var pr))
        {
            roleName = pr.Spec.CharacterNameFa;
            if (recordKnownRole && session.PlayerKnownRoles.TryGetValue(viewerId, out var known))
                known[targetId] = pr.Role;
        }
        var shielded = IsShielded(session, targetId) ? "بله" : "خیر";
        return $"[{sourceLabel}] {targetName} | شخصیت: {roleName} | سپر فعال: {shielded}";
    }

    private static void AddPrivateInsight(ActiveMatchSession session, Guid playerId, string text)
    {
        if (!session.PrivateInsights.TryGetValue(playerId, out var list))
        {
            list = [];
            session.PrivateInsights[playerId] = list;
        }
        list.Insert(0, text);
        if (list.Count > 10) list.RemoveAt(list.Count - 1);
    }

    private static void AddSocialLog(ActiveMatchSession session, string text)
    {
        session.SocialEventLog.Insert(0, text);
        if (session.SocialEventLog.Count > 20) session.SocialEventLog.RemoveAt(session.SocialEventLog.Count - 1);
    }
}