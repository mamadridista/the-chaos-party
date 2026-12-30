using ChaosParty.Domain.Enums;
using ChaosParty.Domain.Exceptions;
using ChaosParty.Domain.MiniGames.Arcade;
using ChaosParty.Domain.MiniGames.FakeIt;
using ChaosParty.Domain.MiniGames.FindTheSpy;
using ChaosParty.Domain.MiniGames.WhoWould;
using ChaosParty.Domain.Services;
using ChaosParty.Domain.Social;

namespace ChaosParty.Application.Matches;

public sealed partial class MatchSessionService
{
    private static readonly TimeSpan ChatCooldown = TimeSpan.FromMilliseconds(1200);
    private static readonly TimeSpan TauntCooldown = TimeSpan.FromMilliseconds(2500);
    private const decimal AllianceLoyaltyBonusCp = 15m;
    private const decimal BetrayalTargetPenaltyCp = 15m;

    public PermanentRolePrivateDto GetPermanentRoleState(Guid matchId, Guid playerId)
    {
        var session = GetSession(matchId);
        lock (session.SyncRoot)
        {
            EnsureParticipant(session, playerId);
            if (!session.PermanentRoles.ContainsKey(playerId))
                throw new DomainException("نقش دائمی در حالت تک‌بازی فعال نیست.");
            return MapPermanentRolePrivate(session, playerId);
        }
    }

    public async Task<PermanentRolePrivateDto> UsePermanentRolePowerAsync(Guid matchId, Guid playerId, Guid? targetPlayerId, CancellationToken ct = default)
    {
        var session = GetSession(matchId);
        var now = DateTimeOffset.UtcNow;
        PermanentRolePrivateDto actorState;
        MatchOverviewDto overview;
        var broadcastRolesToAll = false;

        lock (session.SyncRoot)
        {
            EnsureParticipant(session, playerId);
            EnsureMatchNotPaused(session);

            if (session.Match.Status is MatchStatus.Completed or MatchStatus.Cancelled)
                throw new DomainException("مسابقه به پایان رسیده است.");

            if (!session.PermanentRoles.TryGetValue(playerId, out var role))
                throw new DomainException("نقش دائمی برای این بازیکن یافت نشد.");

            if (!IsRoleUsableInCurrentStatus(session, role))
                throw new DomainException("قدرت‌های نتیجه‌محور فقط پیش از افشای امتیاز راند (بین راندها یا ابتدای راند قبل از امتیازگیری) قابل فعال‌سازی هستند.");

            var isArmingForNextRound = session.Match.Status == MatchStatus.RoundResults;
            var effectiveRound = isArmingForNextRound ? session.Match.CurrentRoundNumber + 1 : session.Match.CurrentRoundNumber;
            // WiseOwl همیشه روی گردونه راند بعدی (CurrentRoundNumber) عمل می‌کند؛ پس نباید در همان اسلات دو بار قابل مصرف باشد
            var usageRoundKey = isArmingForNextRound && role.Role != PermanentCharacterRole.WiseOwl
                ? effectiveRound
                : session.Match.CurrentRoundNumber;

            if (!role.CanUseInRound(usageRoundKey))
                throw new DomainException(role.UsesRemaining <= 0
                    ? "تعداد استفاده از قدرت نقشت در این مسابقه تمام شده است."
                    : "در هر راند فقط یک بار می‌توانی قدرت نقشت را فعال کنی.");

            var spec = role.Spec;
            if (spec.RequiresTarget)
            {
                if (!targetPlayerId.HasValue || !session.PlayerNames.ContainsKey(targetPlayerId.Value))
                    throw new DomainException("باید یک بازیکن هدف معتبر انتخاب کنی.");
                if (!spec.CanTargetSelf && targetPlayerId.Value == playerId)
                    throw new DomainException("نمی‌توانی خودت را هدف این قدرت قرار دهی.");
            }

            var targetId = targetPlayerId ?? Guid.Empty;
            var targetName = targetId != Guid.Empty ? session.PlayerNames.GetValueOrDefault(targetId, "بازیکن") : string.Empty;

            switch (role.Role)
            {
                case PermanentCharacterRole.DetectiveCat:
                    {
                        var targetRole = session.PermanentRoles[targetId];
                        var targetMission = session.PermanentMissions[targetId];
                        session.PlayerKnownRoles[playerId][targetId] = targetRole.Role;
                        AddRoleIntel(session, playerId, $"🔍 [بازرسی] {targetName} = {targetRole.Spec.CharacterNameFa} ({targetRole.Spec.RoleTitleFa}) | مأموریت: {targetMission.Spec.TitleFa}");
                        AddEventFeed(session, "🔍 کارآگاه گربه مخفیانه در حال بررسی یکی از بازیکنان است...");
                        break;
                    }
                case PermanentCharacterRole.ChaosFox:
                    if (isArmingForNextRound) session.PendingNextRoundFoxSwapTarget[playerId] = targetId;
                    else session.RoundFoxSwapTarget[playerId] = targetId;
                    session.HostileTargetedCounts[targetId] = session.HostileTargetedCounts.GetValueOrDefault(targetId) + 1;
                    AddRoleIntel(session, playerId, $"🦊 تله تعویض امتیاز روی {targetName} برای راند {effectiveRound} فعال شد!");
                    AddEventFeed(session, "🦊 یک تله مخفی توسط روباه آشوب کار گذاشته شد!");
                    break;
                case PermanentCharacterRole.TricksterBunny:
                    if (isArmingForNextRound) session.PendingNextRoundGamblerBet[playerId] = targetId;
                    else session.RoundGamblerBet[playerId] = targetId;
                    AddRoleIntel(session, playerId, $"🎩 شرط‌بندی تو برای برنده راند {effectiveRound}: {targetName} (+40 CP)");
                    AddEventFeed(session, "🎩 بانی شیاد روی برنده راند شرط بست!");
                    break;
                case PermanentCharacterRole.CoolBear:
                    if (isArmingForNextRound) session.PendingNextRoundShieldByGuardian[targetId] = playerId;
                    else session.RoundShieldByGuardian[targetId] = playerId;
                    AddRoleIntel(session, playerId, $"🛡️ سپر پولادین روی {targetName} برای راند {effectiveRound} فعال شد.");
                    if (targetId != playerId) AddRoleIntel(session, targetId, $"🛡️ خرس گنگ برای راند {effectiveRound} روی تو سپر پولادین گذاشت!");
                    AddEventFeed(session, $"🛡️ یک سپر دفاعی برای راند {effectiveRound} فعال شد!");
                    broadcastRolesToAll = true;
                    break;
                case PermanentCharacterRole.WiseOwl:
                    {
                        var nextIndex = session.Match.CurrentRoundNumber;
                        if (nextIndex >= session.RoundSchedule.Count)
                            throw new DomainException("این آخرین راند مسابقه است و راند بعدی برای تغییر وجود ندارد!");
                        var usedSet = session.RoundSchedule.ToHashSet();
                        var candidates = AllFifteenMiniGames.Where(g => !usedSet.Contains(g)).ToList();
                        if (candidates.Count == 0)
                            throw new DomainException("مینی‌گیم جایگزین جدیدی در گردونه باقی نمانده است.");
                        var oldGame = session.RoundSchedule[nextIndex];
                        var newGame = candidates[Random.Shared.Next(candidates.Count)];
                        session.RoundSchedule[nextIndex] = newGame;
                        AddRoleIntel(session, playerId, $"🦉 گردونه راند {nextIndex + 1} را تغییر دادی: «{GetMiniGameTitleFa(oldGame)}» ← «{GetMiniGameTitleFa(newGame)}»!");
                        AddEventFeed(session, "🦉 جغد فیلسوف گردونه راند بعدی را تغییر داد!");
                        break;
                    }
                case PermanentCharacterRole.MaskedRaccoon:
                    if (isArmingForNextRound) session.PendingNextRoundPickpocketUsers.Add(playerId);
                    else session.RoundPickpocketUsers.Add(playerId);
                    AddRoleIntel(session, playerId, $"🦝 در پایان راند {effectiveRound}، ۲۰٪ امتیاز نفر اول راند را جیب‌بری می‌کنی!");
                    AddEventFeed(session, "🦝 راکون نقاب‌دار در کمین نفر اول راند است...");
                    break;
                case PermanentCharacterRole.BossLion:
                    session.RoundRoyalDecreeUsers.Add(playerId);
                    session.Match.ApplyBonusCp(playerId, 20m, "ROLE_BOSS_DECREE", now);
                    AddRoleIntel(session, playerId, "🦁 فرمان سلطنتی صادر شد (+20 CP و مصونیت از هدف داغ).");
                    AddEventFeed(session, $"🦁 فرمان سلطنتی در راند {session.Match.CurrentRoundNumber} صادر شد (+20 CP)!");
                    break;
                case PermanentCharacterRole.SecretPenguin:
                    {
                        var targetRole = session.PermanentRoles[targetId];
                        session.PlayerKnownRoles[playerId][targetId] = targetRole.Role;
                        session.Match.ApplyBonusCp(playerId, 25m, "ROLE_PENGUIN_COVERT", now);
                        AddRoleIntel(session, playerId, $"🐧 [عملیات مخفی] {targetName} = {targetRole.Spec.CharacterNameFa} ({targetRole.Spec.RoleTitleFa}) | +25 CP!");
                        AddEventFeed(session, $"🐧 عملیات مخفی پنگوئن در راند {session.Match.CurrentRoundNumber} اجرا شد!");
                        break;
                    }
                case PermanentCharacterRole.PartyMonkey:
                    if (isArmingForNextRound) session.PendingNextRoundPartyLinks[playerId] = targetId;
                    else session.RoundPartyLinks[playerId] = targetId;
                    AddRoleIntel(session, playerId, $"🐵 لینک پارتی با {targetName} برای راند {effectiveRound} برقرار شد!");
                    AddRoleIntel(session, targetId, $"🎉 میمون پارتی تو را شریک راند {effectiveRound} کرد!");
                    AddEventFeed(session, "🎉 لینک پارتی روی یکی از بازیکنان فعال شد!");
                    broadcastRolesToAll = true;
                    break;
                case PermanentCharacterRole.DramaLlama:
                    if (!isArmingForNextRound && session.RoundRoyalDecreeUsers.Contains(targetId))
                        throw new DomainException("این بازیکن تحت فرمان سلطنتی است و نمی‌تواند هدف داغ شود!");
                    if (isArmingForNextRound)
                    {
                        session.PendingNextRoundHotTargetPlayerId = targetId;
                        session.PendingNextRoundHotTargetLlamaId = playerId;
                    }
                    else
                    {
                        session.RoundHotTargetPlayerId = targetId;
                        session.RoundHotTargetLlamaId = playerId;
                    }
                    AddRoleIntel(session, playerId, $"🦙 {targetName} را «🔥 هدف داغ» راند {effectiveRound} کردی!");
                    AddEventFeed(session, $"🔥 خبر فوری! «{targetName}» هدف داغ راند {effectiveRound} شد!");
                    break;
            }

            role.ConsumeUse(usageRoundKey);
            session.LastUpdatedUtc = now;
            actorState = MapPermanentRolePrivate(session, playerId);
            overview = MapMatchOverview(session);
        }

        await _notifier.NotifyMatchUpdatedAsync(overview, ct);
        if (broadcastRolesToAll) await BroadcastAllPermanentRolesAsync(session, ct);
        else await _notifier.NotifyRolePrivateStateAsync(actorState, ct);
        return actorState;
    }

    public async Task<GrandRevealStateDto> SubmitRoleGuessesAsync(Guid matchId, Guid playerId, IReadOnlyDictionary<Guid, PermanentCharacterRole> guesses, CancellationToken ct = default)
    {
        var session = GetSession(matchId);
        GrandRevealStateDto revealDto;
        MatchOverviewDto? completedOverview = null;
        PhaseTimerDto? completedTimer = null;

        lock (session.SyncRoot)
        {
            EnsureParticipant(session, playerId);
            EnsureMatchNotPaused(session);
            if (session.GrandRevealPhase != GrandRevealPhase.RoleGuessing)
                throw new DomainException("در حال حاضر مرحله حدس نقش‌ها فعال نیست.");

            var clean = new Dictionary<Guid, PermanentCharacterRole>();
            var usedRoles = new HashSet<PermanentCharacterRole>();
            foreach (var (targetId, guessedRole) in guesses)
            {
                if (targetId != playerId &&
                    session.PlayerNames.ContainsKey(targetId) &&
                    session.PermanentRoles.ContainsKey(targetId) &&
                    Enum.IsDefined(guessedRole))
                {
                    if (!usedRoles.Add(guessedRole))
                        throw new DomainException("هر نقش دائمی در مسابقه یکتاست؛ نمی‌توانی یک نقش را برای چند بازیکن انتخاب کنی.");
                    clean[targetId] = guessedRole;
                }
            }

            session.RoleGuesses[playerId] = clean;
            session.LastUpdatedUtc = DateTimeOffset.UtcNow;

            var activeIds = session.Match.Players
                .Where(p => p.Status is MatchPlayerStatus.Active or MatchPlayerStatus.Jailed)
                .Select(p => p.PlayerId).ToList();

            if (activeIds.Count > 0 && activeIds.All(session.RoleGuesses.ContainsKey))
                FinalizeGrandRevealLocked(session);

            revealDto = MapGrandRevealState(session);
            if (revealDto.Phase == GrandRevealPhase.Completed)
            {
                completedOverview = MapMatchOverview(session);
                completedTimer = MapTimerDto(session);
                SaveCompletedHistoryLocked(session, _store);
            }
        }

        await _notifier.NotifyGrandRevealStateAsync(revealDto, ct);
        if (completedOverview is not null) await _notifier.NotifyMatchUpdatedAsync(completedOverview, ct);
        if (completedTimer is not null) await _notifier.NotifyTimerUpdatedAsync(completedTimer, ct);
        return revealDto;
    }

    public Task<GrandRevealStateDto> FinalizeGrandRevealAsync(Guid matchId, Guid? requestingPlayerId = null, CancellationToken ct = default) =>
        FinalizeGrandRevealInternalAsync(matchId, requestingPlayerId, null, ct);

    private async Task<GrandRevealStateDto> FinalizeGrandRevealInternalAsync(Guid matchId, Guid? requestingPlayerId, int? expectedTimerVersion, CancellationToken ct)
    {
        var session = GetSession(matchId);
        GrandRevealStateDto revealDto;
        MatchOverviewDto overview;
        PhaseTimerDto timer;

        lock (session.SyncRoot)
        {
            if (expectedTimerVersion.HasValue && session.PhaseTimerVersion != expectedTimerVersion.Value)
                return MapGrandRevealState(session);

            EnsureHostIfSpecified(session, requestingPlayerId);
            EnsureMatchNotPaused(session);

            if (session.GrandRevealPhase == GrandRevealPhase.NotStarted)
                throw new DomainException("مراسم افشای پایانی هنوز آغاز نشده است.");

            if (session.GrandRevealPhase != GrandRevealPhase.Completed)
            {
                FinalizeGrandRevealLocked(session);
                SaveCompletedHistoryLocked(session, _store);
            }
            revealDto = MapGrandRevealState(session);
            overview = MapMatchOverview(session);
            timer = MapTimerDto(session);
        }

        await _notifier.NotifyGrandRevealStateAsync(revealDto, ct);
        await _notifier.NotifyMatchUpdatedAsync(overview, ct);
        await _notifier.NotifyTimerUpdatedAsync(timer, ct);
        return revealDto;
    }

    public async Task<LiveTauntDto> SendTauntAsync(Guid matchId, Guid playerId, string message, CancellationToken ct = default)
    {
        var session = GetSession(matchId);
        var cleanMsg = (message ?? string.Empty).Trim();
        if (cleanMsg.Length == 0 || cleanMsg.Length > 80)
            throw new DomainException("متن کل‌کل نامعتبر است.");

        LiveTauntDto dto;
        lock (session.SyncRoot)
        {
            EnsureParticipant(session, playerId);
            EnsureMatchNotPaused(session);

            var (isAllowed, _, _, lockedReason) = GetChatAvailability(session);
            if (!isAllowed)
                throw new DomainException(lockedReason ?? "کل‌کل در این فاز بازی قفل است.");

            var now = DateTimeOffset.UtcNow;
            if (session.LastTauntUtc.TryGetValue(playerId, out var last) && now - last < TauntCooldown)
                throw new DomainException("کمی صبر کن و دوباره کل‌کل بفرست.");

            session.LastTauntUtc[playerId] = now;
            var name = session.PlayerNames[playerId];
            var charKey = session.GrandRevealPhase == GrandRevealPhase.Completed &&
                          session.PermanentRoles.TryGetValue(playerId, out var r)
                ? r.Spec.CharacterKey : "mystery";

            dto = new LiveTauntDto(session.MatchId, session.RoomCode, playerId, name, charKey, cleanMsg, now);
        }

        await _notifier.NotifyLiveTauntAsync(dto, ct);
        return dto;
    }

    public async Task<ChatMessageDto> SendChatMessageAsync(Guid matchId, Guid senderId, string text, string? requestedChannel = "room", CancellationToken ct = default)
    {
        var session = GetSession(matchId);
        var cleanText = (text ?? string.Empty).Trim();
        if (cleanText.Length == 0) throw new DomainException("پیام نمی‌تواند خالی باشد.");
        if (cleanText.Length > 180) cleanText = cleanText[..180];

        ChatMessageDto dto;
        List<Guid>? recipients = null;

        lock (session.SyncRoot)
        {
            EnsureParticipant(session, senderId);
            EnsureMatchNotPaused(session);

            var now = DateTimeOffset.UtcNow;
            if (session.LastChatUtc.TryGetValue(senderId, out var last) && now - last < ChatCooldown)
                throw new DomainException("ارسال پیام خیلی سریع است؛ کمی صبر کن.");

            var (isAllowed, activeChannel, _, lockedReason) = GetChatAvailability(session);
            if (!isAllowed)
                throw new DomainException(lockedReason ?? "چت در این فاز بازی غیرفعال است.");

            session.LastChatUtc[senderId] = now;
            var senderName = session.PlayerNames[senderId];

            var effectiveChannel = activeChannel;

            if (effectiveChannel == "table" && session.ArcadeGame is not null)
            {
                var snap = session.ArcadeGame.GetPublicSnapshot();
                var myPair = snap.Pairs.FirstOrDefault(p => p.MemberIds.Contains(senderId));
                if (myPair is not null && myPair.MemberIds.Count > 1)
                {
                    recipients = myPair.MemberIds.ToList();
                    var scopeKey = $"{session.Match.CurrentRoundNumber}:{snap.SubRound}:{myPair.GroupLabel}";
                    dto = new ChatMessageDto(Guid.NewGuid(), session.MatchId, session.RoomCode, "table", senderId, senderName, cleanText, now);
                    if (!session.ScopedChatMessages.TryGetValue(scopeKey, out var scopedList))
                    {
                        scopedList = [];
                        session.ScopedChatMessages[scopeKey] = scopedList;
                    }
                    scopedList.Add(dto);
                    if (scopedList.Count > 30) scopedList.RemoveAt(0);
                }
                else
                {
                    throw new DomainException("در این مرحله میز گفتگویی برای تو فعال نیست.");
                }
            }
            else
            {
                dto = CreateAndStoreRoomChat(session, senderId, senderName, cleanText, now);
            }
        }

        await _notifier.NotifyChatMessageAsync(dto, recipients, ct);
        return dto;
    }

    private static ChatMessageDto CreateAndStoreRoomChat(ActiveMatchSession session, Guid senderId, string senderName, string cleanText, DateTimeOffset now)
    {
        var dto = new ChatMessageDto(Guid.NewGuid(), session.MatchId, session.RoomCode, "room", senderId, senderName, cleanText, now);
        session.RoomChatMessages.Add(dto);
        if (session.RoomChatMessages.Count > 50) session.RoomChatMessages.RemoveAt(0);
        return dto;
    }

    public static (bool IsAllowed, string Channel, string? LabelFa, string? LockedReasonFa) GetChatAvailability(ActiveMatchSession session)
    {
        if (session.GrandRevealPhase == GrandRevealPhase.RoleGuessing)
            return (false, "none", null, "در مرحله حدس نقش‌ها، چت برای جلوگیری از لو رفتن نقش‌ها قفل است.");

        if (session.GrandRevealPhase == GrandRevealPhase.Completed ||
            session.Match.Status is MatchStatus.RoundResults or MatchStatus.Completed)
            return (true, "room", "💬 چت اتاق", null);

        if (session.ActiveMiniGame == ActiveMiniGameType.FindTheSpy && session.FindTheSpy is not null)
        {
            return session.FindTheSpy.Phase switch
            {
                FindTheSpyPhase.DiscussionAndVoting or FindTheSpyPhase.VotePreparation or FindTheSpyPhase.RunoffVoting => (true, "room", "💬 چت بحث و شناسایی جاسوس", null),
                FindTheSpyPhase.Completed => (true, "room", "💬 چت پایان بازی", null),
                _ => (false, "none", null, "چت فقط در فاز بحث و رأی‌گیری جاسوس باز می‌شود.")
            };
        }
        if (session.ActiveMiniGame == ActiveMiniGameType.FakeIt && session.FakeIt is not null)
        {
            return session.FakeIt.Phase is FakeItPhase.QuestionResult or FakeItPhase.Completed
                ? (true, "room", "💬 چت نتیجه", null)
                : (false, "none", null, "هنگام نوشتن و رأی به جواب جعلی، چت قفل است.");
        }
        if (session.ActiveMiniGame == ActiveMiniGameType.WhoWould && session.WhoWould is not null)
        {
            return session.WhoWould.Phase is WhoWouldPhase.QuestionResult or WhoWouldPhase.Completed
                ? (true, "room", "💬 چت نورافکن", null)
                : (false, "none", null, "در زمان رأی‌گیری مخفی، چت قفل است.");
        }
        if (session.ArcadeGame is not null)
        {
            var snap = session.ArcadeGame.GetPublicSnapshot();
            if (snap.IsCompleted || snap.PhaseCode is "REVEAL" or "RESULT" or "VERDICT" or "RESOLVE" or "BOOM" or "RAID_END")
                return (true, "room", "💬 چت اتاق", null);

            return snap.GameKind switch
            {
                ArcadeGameKind.SplitOrSteal => (true, "table", "💬 مذاکره خصوصی میز", null),
                ArcadeGameKind.PoisonedChalice => (true, "table", "💬 بلوف خصوصی دوئل", null),
                ArcadeGameKind.SheriffAndSmuggler when snap.PhaseCode == "PACK" => (false, "none", null, "هنگام بستن چمدان‌ها، چت قفل است."),
                ArcadeGameKind.SheriffAndSmuggler => (true, "room", "💬 بازجویی گمرک", null),
                ArcadeGameKind.ChaosCourt when snap.PhaseCode == "DEFENSE" => (false, "none", null, "متهمان در حال نوشتن دفاعیه هستند."),
                ArcadeGameKind.ChaosCourt => (true, "room", "💬 بحث هیئت‌منصفه", null),
                ArcadeGameKind.MinorityRule => (true, "room", "💬 کل‌کل تله اکثریت", null),
                ArcadeGameKind.MexicanStandoff => (true, "room", "💬 دیپلماسی دوئل", null),
                ArcadeGameKind.PiratesSplit => (true, "room", "💬 مذاکره خدمه کشتی", null),
                ArcadeGameKind.MysterySwap => (true, "room", "💬 بلوف صندوق‌ها", null),
                ArcadeGameKind.OverloadedElevator => (true, "room", "💬 چانه‌زنی آسانسور", null),
                _ => (false, "none", null, "در این فاز سریع، تمرکز روی بازی است و چت قفل است.")
            };
        }
        return (true, "room", "💬 چت اتاق", null);
    }

    private static bool IsRoleUsableInCurrentStatus(ActiveMatchSession session, AssignedPermanentRole role)
    {
        if (session.Match.Status is MatchStatus.Completed or MatchStatus.Cancelled or MatchStatus.Paused)
            return false;
        if (session.Match.Status == MatchStatus.RoundResults)
            return role.Role != PermanentCharacterRole.BossLion && role.Role != PermanentCharacterRole.SecretPenguin;
        if (role.Role is PermanentCharacterRole.DetectiveCat or PermanentCharacterRole.WiseOwl
            or PermanentCharacterRole.BossLion or PermanentCharacterRole.SecretPenguin)
            return true;
        return IsInPreScoringOpeningPhase(session);
    }

    private static bool IsInPreScoringOpeningPhase(ActiveMatchSession session)
    {
        if (session.FindTheSpy is not null)
            return session.FindTheSpy.Phase is FindTheSpyPhase.RoleReveal or FindTheSpyPhase.ClueSubmission &&
                   session.FindTheSpy.CurrentClueRound <= 1;
        if (session.FakeIt is not null)
            return session.FakeIt.CurrentQuestionIndex == 0 &&
                   session.FakeIt.Phase is FakeItPhase.QuestionReveal or FakeItPhase.FakeSubmission;
        if (session.WhoWould is not null)
            return session.WhoWould.CurrentQuestionIndex == 0 &&
                   session.WhoWould.Phase is WhoWouldPhase.QuestionReveal or WhoWouldPhase.Selection;
        if (session.ArcadeGame is not null)
        {
            var snap = session.ArcadeGame.GetPublicSnapshot();
            if (snap.IsCompleted || snap.SubRound > 1) return false;
            return snap.PhaseCode is "CHOOSE" or "ACTIVE_PASS_0" or "BID" or "PACK" or "VOTE"
                or "DEFENSE" or "DECIDE_S0" or "AIM" or "PROPOSE" or "TURN" or "POISON";
        }
        return false;
    }

    private static void AssignPermanentRolesAndMissions(ActiveMatchSession session, Random rng)
    {
        var rolePool = PermanentSocialCatalog.AllRoles.Select(r => r.Role).OrderBy(_ => rng.Next()).ToList();
        var missionPool = PermanentSocialCatalog.AllMissions.Select(m => m.Type).OrderBy(_ => rng.Next()).ToList();

        for (var i = 0; i < session.PlayerOrder.Count; i++)
        {
            var pid = session.PlayerOrder[i];
            session.PermanentRoles[pid] = new AssignedPermanentRole(pid, rolePool[i % rolePool.Count]);

            var missionType = missionPool[i % missionPool.Count];
            var mSpec = PermanentSocialCatalog.GetMissionSpec(missionType);
            Guid? targetId = null;
            var targetName = string.Empty;
            if (mSpec.RequiresTargetPlayer)
            {
                var others = session.PlayerOrder.Where(id => id != pid).ToList();
                targetId = others[rng.Next(others.Count)];
                targetName = session.PlayerNames[targetId.Value];
            }
            session.PermanentMissions[pid] = new AssignedPermanentMission(pid, missionType, targetId, targetName);
        }
        AddEventFeed(session, "🎭 شخصیت‌ها، نقش‌های دائمی و مأموریت‌های مخفی کل مسابقه توزیع شدند!");
    }

    private static ShowTwistType PickRoundTwist(ActiveMatchSession session, Random rng)
    {
        if (!session.IsMultiRound || session.Match.CurrentRoundNumber == 1) return ShowTwistType.Normal;
        if (session.Match.CurrentRoundNumber >= session.Match.TotalRounds) return ShowTwistType.GoldenRound;
        var roll = rng.Next(100);
        if (roll < 25) return ShowTwistType.GoldenRound;
        if (roll < 45) return ShowTwistType.SpeedRound;
        if (roll < 60) return ShowTwistType.BlindLeaderboard;
        return ShowTwistType.Normal;
    }

    private MatchOverviewDto? SettleCurrentRoundIfCompleted(ActiveMatchSession session, out bool shouldMarkRoomCompleted)
    {
        shouldMarkRoomCompleted = false;
        if (session.LastSettledRoundNumber == session.Match.CurrentRoundNumber) return null;

        Dictionary<Guid, decimal> roundCp;

        if (session.ActiveMiniGame == ActiveMiniGameType.FindTheSpy)
        {
            if (session.FindTheSpy?.Phase != FindTheSpyPhase.Completed) return null;
            var disconnectedIds = session.Match.Players
                .Where(p => p.Status is MatchPlayerStatus.Disconnected or MatchPlayerStatus.Withdrawn)
                .Select(p => p.PlayerId)
                .ToHashSet();

            // امتیاز مستقیم و متعادل برای FindTheSpy بدون افت شدید میانگین در اتاق‌های شلوغ؛ بازیکن قطع‌شده ۰ می‌گیرد
            roundCp = session.FindTheSpy.TurnOrder.ToDictionary(
                id => id,
                id => disconnectedIds.Contains(id) ? 0m : session.FindTheSpy.CpRewards.GetValueOrDefault(id, 0m));
        }
        else
        {
            IReadOnlyDictionary<Guid, decimal?>? rawScores = session.ActiveMiniGame switch
            {
                ActiveMiniGameType.FakeIt when session.FakeIt?.Phase == FakeItPhase.Completed =>
                    session.FakeIt.GetFinalRawScores(),
                ActiveMiniGameType.WhoWould when session.WhoWould?.Phase == WhoWouldPhase.Completed =>
                    session.WhoWould.GetFinalRawScores(),
                _ when session.ArcadeGame is not null && session.ArcadeGame.IsCompleted =>
                    session.ArcadeGame.GetFinalRawScores(),
                _ => null
            };
            if (rawScores is null) return null;
            roundCp = ScoringTable.CalculateRoundCp(rawScores);
        }

        var now = DateTimeOffset.UtcNow;
        var round = session.Match.CurrentRoundNumber;

        if (!session.IsMultiRound)
        {
            session.Match.LockCurrentRound();
            session.Match.ResolveRoundWithDirectCp(roundCp, now);
            session.LastSettledRoundNumber = round;
            session.CompletedAtUtc = now;
            if (!session.RoomMarkedCompleted)
            {
                session.RoomMarkedCompleted = true;
                shouldMarkRoomCompleted = true;
            }
            SaveCompletedHistoryLocked(session, _store);
            return MapMatchOverview(session);
        }

        var isFinal = round >= session.Match.TotalRounds;
        var preRoundCrownHolder = session.RoundStartCrownHolderId;
        var baseRankMap = ComputeRankMap(roundCp);
        var roundWinnerIds = baseRankMap.Where(kv => kv.Value == 1).Select(kv => kv.Key).ToHashSet();

        if (session.CurrentTwist == ShowTwistType.GoldenRound)
        {
            foreach (var pid in session.PlayerOrder) roundCp[pid] = Math.Round(roundCp.GetValueOrDefault(pid) * 1.5m, 1);
            AddEventFeed(session, $"✨ راند طلایی اعمال شد! امتیازهای راند {round} ضربدر ۱.۵ شدند!");
        }
        else if (session.CurrentTwist == ShowTwistType.SpeedRound)
        {
            foreach (var pid in session.PlayerOrder)
                if (roundCp.GetValueOrDefault(pid) > 0) roundCp[pid] += 15m;
        }

        // رأی آشوب UNDERDOG_DOUBLE: دو برابر شدن امتیاز نفر آخر جدول در این راند
        if (session.UnderdogDoubleActiveThisRound)
        {
            var preBoard = session.Match.GetFinalLeaderboard();
            if (preBoard.Count > 0)
            {
                var minTotal = preBoard[^1].TotalCp;
                var underdogs = preBoard.Where(p => p.TotalCp == minTotal).Select(p => p.PlayerId).ToList();
                foreach (var uid in underdogs)
                {
                    if (roundCp.GetValueOrDefault(uid) > 0)
                        roundCp[uid] = Math.Round(roundCp[uid] * 2m, 1);
                }
                AddEventFeed(session, $"🔥 قانون آشوب (۲× نفر آخر): امتیاز این راند {string.Join("، ", underdogs.Select(id => session.PlayerNames[id]))} دو برابر شد!");
            }
        }

        // پاداش وفاداری اتحاد (+15 CP) برای اتحادهای بدون خیانت و کسر جریمه خیانت (-15 CP) از هدف
        var roundBetrayals = session.Social.Betrayals.Where(b => b.RoundNumber == round).ToList();
        var betrayedAllianceIds = roundBetrayals.Select(b => b.AllianceId).ToHashSet();
        foreach (var alliance in session.Social.Alliances.Where(a => a.RoundNumber == round))
        {
            if (betrayedAllianceIds.Contains(alliance.Id)) continue;
            foreach (var memberId in alliance.MemberIds)
            {
                if (roundCp.GetValueOrDefault(memberId) > 0)
                    roundCp[memberId] += AllianceLoyaltyBonusCp;
            }
        }
        foreach (var betrayal in roundBetrayals)
        {
            if (roundCp.ContainsKey(betrayal.TargetId))
                roundCp[betrayal.TargetId] = Math.Max(0m, roundCp[betrayal.TargetId] - BetrayalTargetPenaltyCp);
        }

        if (isFinal)
        {
            foreach (var (pid, role) in session.PermanentRoles)
            {
                if (role.Role == PermanentCharacterRole.SecretPenguin && session.RoundStartBottomHalfIds.Contains(pid))
                {
                    roundCp[pid] = Math.Round(roundCp.GetValueOrDefault(pid) * 1.5m, 1);
                    AddEventFeed(session, "🐧 سلاح کامبک پنگوئن مخفی در فینال فعال شد! (۱.۵×)");
                }
            }
        }

        foreach (var (shieldedId, guardianId) in session.RoundShieldByGuardian)
        {
            if (roundCp.GetValueOrDefault(shieldedId) < 40m) roundCp[shieldedId] = 40m;
            if (shieldedId != guardianId && baseRankMap.GetValueOrDefault(shieldedId, 99) <= 2)
            {
                roundCp[guardianId] = roundCp.GetValueOrDefault(guardianId) + 20m;
                AddRoleIntel(session, guardianId, "🐻 هم‌تیمی محافظت‌شده‌ات جزو ۲ نفر اول شد! (+20 CP)");
            }
        }

        foreach (var (monkeyId, partnerId) in session.RoundPartyLinks)
        {
            var avg = Math.Round((roundCp.GetValueOrDefault(monkeyId) + roundCp.GetValueOrDefault(partnerId)) / 2m, 1);
            roundCp[monkeyId] = avg + 10m;
            roundCp[partnerId] = avg + 10m;
            AddEventFeed(session, "🎉 لینک پارتی فعال شد! امتیاز میمون و شریکش میانگین + ۱۰ CP شد!");
        }

        foreach (var (pid, _) in session.PermanentRoles.Where(kv => kv.Value.Role == PermanentCharacterRole.PartyMonkey))
        {
            if (session.PartyMonkeyFeverNextRound.Remove(pid))
            {
                roundCp[pid] = roundCp.GetValueOrDefault(pid) + 15m;
                AddRoleIntel(session, pid, "🔥 تب هیجان پارتی! +15 CP بونوس انرژی گرفتی!");
            }
            var inTopHalf = baseRankMap.GetValueOrDefault(pid, 99) <= Math.Max(2, session.PlayerOrder.Count / 2);
            if (inTopHalf)
            {
                session.PartyMonkeyTopHalfStreak[pid] = session.PartyMonkeyTopHalfStreak.GetValueOrDefault(pid) + 1;
                if (session.PartyMonkeyTopHalfStreak[pid] >= 2)
                {
                    session.PartyMonkeyFeverNextRound.Add(pid);
                    session.PartyMonkeyTopHalfStreak[pid] = 0;
                    AddRoleIntel(session, pid, "🎉 وارد حالت «تب هیجان» شدی! راند بعدی +15 CP می‌گیری!");
                }
            }
            else session.PartyMonkeyTopHalfStreak[pid] = 0;
        }

        foreach (var (foxId, targetId) in session.RoundFoxSwapTarget)
        {
            if (IsShielded(session, targetId))
            {
                AddRoleIntel(session, foxId, $"🛡️ تله تعویض تو روی {session.PlayerNames[targetId]} توسط سپر خنثی شد!");
                continue;
            }
            var foxCp = roundCp.GetValueOrDefault(foxId);
            var targetCp = roundCp.GetValueOrDefault(targetId);
            if (targetCp > foxCp)
            {
                roundCp[foxId] = targetCp;
                roundCp[targetId] = foxCp;
                AddEventFeed(session, $"🦊 روباه آشوب امتیاز این راند خودش را با {session.PlayerNames[targetId]} جابه‌جا کرد!");
            }
            else
            {
                roundCp[foxId] = foxCp + 10m;
                AddRoleIntel(session, foxId, $"🦊 بدون نیاز به تعویض از {session.PlayerNames[targetId]} جلو زدی (+10 CP)!");
            }
        }

        foreach (var raccoonId in session.RoundPickpocketUsers)
        {
            var topOther = roundCp.Where(kv => kv.Key != raccoonId).OrderByDescending(kv => kv.Value).FirstOrDefault();
            if (topOther.Key != Guid.Empty && topOther.Value > 0)
            {
                if (IsShielded(session, topOther.Key))
                    AddRoleIntel(session, raccoonId, $"🛡️ سپر دفاعی مانع جیب‌بری از {session.PlayerNames[topOther.Key]} شد!");
                else
                {
                    var stolen = Math.Round(topOther.Value * 0.2m, 1);
                    roundCp[topOther.Key] = Math.Max(0m, roundCp[topOther.Key] - stolen);
                    roundCp[raccoonId] = roundCp.GetValueOrDefault(raccoonId) + stolen;
                    session.HostileTargetedCounts[topOther.Key] = session.HostileTargetedCounts.GetValueOrDefault(topOther.Key) + 1;
                    AddEventFeed(session, $"🦝 راکون نقاب‌دار {stolen} CP از نفر اول این راند جیب‌بری کرد!");
                }
            }
        }

        foreach (var (thiefId, preferredTarget) in session.RoundStealCardTargets)
        {
            var victimId = preferredTarget.HasValue && preferredTarget.Value != thiefId && roundCp.ContainsKey(preferredTarget.Value)
                ? preferredTarget.Value
                : roundCp.Where(kv => kv.Key != thiefId).OrderByDescending(kv => kv.Value).FirstOrDefault().Key;

            if (victimId == Guid.Empty || roundCp.GetValueOrDefault(victimId) <= 0) continue;
            if (IsShielded(session, victimId))
                AddPrivateInsight(session, thiefId, $"🛡️ سپر {session.PlayerNames[victimId]} جلوی کارت سرقت تو را گرفت!");
            else
            {
                var stolen = Math.Min(CardStealAmountCp, roundCp[victimId]);
                roundCp[victimId] -= stolen;
                roundCp[thiefId] = roundCp.GetValueOrDefault(thiefId) + stolen;
                session.HostileTargetedCounts[victimId] = session.HostileTargetedCounts.GetValueOrDefault(victimId) + 1;
                AddSocialLog(session, $"💰 کارت سرقت اجرا شد! {session.PlayerNames[thiefId]} مقدار {stolen} CP از {session.PlayerNames[victimId]} دزدید.");
            }
        }

        foreach (var swapperId in session.RoundVoteSwapBoostPlayers)
        {
            var myScore = roundCp.GetValueOrDefault(swapperId);
            var nextHigher = roundCp.Where(kv => kv.Key != swapperId && kv.Value > myScore).OrderBy(kv => kv.Value).FirstOrDefault();
            if (nextHigher.Key != Guid.Empty && !IsShielded(session, nextHigher.Key))
            {
                var diff = Math.Min(25m, nextHigher.Value - myScore);
                roundCp[swapperId] = myScore + Math.Max(CardVoteSwapBonusCp, diff);
                AddSocialLog(session, $"🔄 کارت ارتقای رتبه {session.PlayerNames[swapperId]} را یک پله بالا برد!");
            }
            else
            {
                roundCp[swapperId] = myScore + CardVoteSwapBonusCp;
            }
        }

        foreach (var (gamblerId, predictedId) in session.RoundGamblerBet)
        {
            if (roundWinnerIds.Contains(predictedId))
            {
                var streak = session.GamblerCorrectStreak.GetValueOrDefault(gamblerId);
                var payout = 40m + streak * 10m;
                roundCp[gamblerId] = roundCp.GetValueOrDefault(gamblerId) + payout;
                session.GamblerCorrectStreak[gamblerId] = streak + 1;
                AddEventFeed(session, $"🎩 شرط‌بندی بانی شیاد درست از آب درآمد! (+{payout} CP)");
            }
            else
            {
                session.GamblerCorrectStreak[gamblerId] = 0;
                AddRoleIntel(session, gamblerId, $"🎩 شرط‌بندی روی {session.PlayerNames[predictedId]} نگرفت.");
            }
        }

        foreach (var (pid, _) in session.PermanentRoles.Where(kv => kv.Value.Role == PermanentCharacterRole.WiseOwl))
        {
            if (baseRankMap.GetValueOrDefault(pid, 99) <= 3)
            {
                var bonus = Math.Round(roundCp.GetValueOrDefault(pid) * 0.1m, 1);
                roundCp[pid] = roundCp.GetValueOrDefault(pid) + bonus;
                AddRoleIntel(session, pid, $"🦉 ثبات استراتژیک جغد (+{bonus} CP)");
            }
        }

        if (session.RoundHotTargetPlayerId.HasValue &&
            session.RoundHotTargetLlamaId.HasValue &&
            !session.RoundRoyalDecreeUsers.Contains(session.RoundHotTargetPlayerId.Value))
        {
            var hotId = session.RoundHotTargetPlayerId.Value;
            var llamaId = session.RoundHotTargetLlamaId.Value;
            session.HostileTargetedCounts[hotId] = session.HostileTargetedCounts.GetValueOrDefault(hotId) + 1;
            var hotScore = roundCp.GetValueOrDefault(hotId);
            var beaters = session.PlayerOrder.Where(id => id != hotId && roundCp.GetValueOrDefault(id) > hotScore).ToList();
            foreach (var b in beaters) roundCp[b] += 10m;
            var commission = Math.Min(35m, beaters.Count * 15m);
            if (commission > 0)
            {
                roundCp[llamaId] = roundCp.GetValueOrDefault(llamaId) + commission;
                AddEventFeed(session, $"🔥 {beaters.Count} نفر از هدف داغ ({session.PlayerNames[hotId]}) جلو زدند (+10 CP) و لاما +{commission} CP پورسانت برد!");
            }
        }

        foreach (var (pid, _) in session.PermanentRoles.Where(kv => kv.Value.Role == PermanentCharacterRole.DramaLlama))
        {
            if (!session.RoundFoxSwapTarget.Values.Contains(pid) && session.RoundHotTargetPlayerId != pid)
                roundCp[pid] = roundCp.GetValueOrDefault(pid) + 10m;
        }

        if (preRoundCrownHolder.HasValue)
        {
            var crownRoundScore = roundCp.GetValueOrDefault(preRoundCrownHolder.Value);
            var hunters = session.PlayerOrder.Where(id => id != preRoundCrownHolder.Value && roundCp.GetValueOrDefault(id) > crownRoundScore).ToList();
            if (hunters.Count > 0)
            {
                foreach (var h in hunters) roundCp[h] += 20m;
                AddEventFeed(session, $"👑 شکار تاج! {hunters.Count} بازیکن از صدرنشین جدول جلو زدند (+20 CP)!");
            }
        }

        var finalRoundRankMap = ComputeRankMap(roundCp);
        foreach (var (pid, rnk) in finalRoundRankMap)
            if (session.PlayerRoundRanks.TryGetValue(pid, out var list)) list.Add(rnk);

        session.Match.LockCurrentRound();
        session.Match.ResolveRoundWithDirectCp(roundCp, now);
        session.LastSettledRoundNumber = round;

        var postLeaderboard = session.Match.GetFinalLeaderboard();
        if (postLeaderboard.Count > 0)
        {
            var leaderId = postLeaderboard[0].PlayerId;
            if (session.PermanentRoles.TryGetValue(leaderId, out var leaderRole) && leaderRole.Role == PermanentCharacterRole.BossLion)
            {
                if (session.Match.Status != MatchStatus.Completed) session.Match.ApplyBonusCp(leaderId, 10m, "ROLE_BOSS_CROWN_TAX", now);
                else session.Match.ApplyEndgameBonusCp(leaderId, 10m, "ROLE_BOSS_CROWN_TAX", now);
                AddRoleIntel(session, leaderId, "👑 مالیات تاج! به عنوان نفر اول جدول +10 CP گرفتی.");
            }
        }

        if (session.Match.Status == MatchStatus.RoundResults)
        {
            PrepareChaosVoteForResults(session);
        }
        else if (session.Match.Status == MatchStatus.Completed)
        {
            session.CompletedAtUtc = now;
            if (!session.RoomMarkedCompleted)
            {
                session.RoomMarkedCompleted = true;
                shouldMarkRoomCompleted = true;
            }
            session.GrandRevealPhase = GrandRevealPhase.RoleGuessing;
            AddEventFeed(session, "🎭 راند آخر تمام شد! مراسم «افشای بزرگ» شروع شد!");
        }

        return MapMatchOverview(session);
    }

    private static bool IsShielded(ActiveMatchSession session, Guid playerId) =>
        session.RoundShieldByGuardian.ContainsKey(playerId) || session.ShieldedPlayerIds.Contains(playerId);

    private static void FinalizeGrandRevealLocked(ActiveMatchSession session)
    {
        var now = DateTimeOffset.UtcNow;
        var correctGuessesByPlayer = session.PlayerOrder.ToDictionary(id => id, _ => 0);
        var timesGuessedCorrectly = session.PlayerOrder.ToDictionary(id => id, _ => 0);

        foreach (var (guesserId, guessMap) in session.RoleGuesses)
        {
            foreach (var (targetId, guessedRole) in guessMap)
            {
                if (session.PermanentRoles.TryGetValue(targetId, out var actual) && actual.Role == guessedRole)
                {
                    correctGuessesByPlayer[guesserId] = correctGuessesByPlayer.GetValueOrDefault(guesserId) + 1;
                    timesGuessedCorrectly[targetId] = timesGuessedCorrectly.GetValueOrDefault(targetId) + 1;
                }
            }
        }

        var roleGuessBonusMap = new Dictionary<Guid, decimal>();
        var extraRoleBonusMap = session.PlayerOrder.ToDictionary(id => id, _ => 0m);

        foreach (var pid in session.PlayerOrder)
        {
            var role = session.PermanentRoles[pid];
            var correctCount = correctGuessesByPlayer[pid];
            var perGuess = role.Role == PermanentCharacterRole.DetectiveCat ? 25m : 15m;
            var guessBonus = correctCount * perGuess;
            roleGuessBonusMap[pid] = guessBonus;
            if (guessBonus > 0) session.Match.ApplyEndgameBonusCp(pid, guessBonus, "GRAND_REVEAL_GUESSES", now);
            if (role.Role == PermanentCharacterRole.MaskedRaccoon && timesGuessedCorrectly[pid] == 0)
            {
                extraRoleBonusMap[pid] += 25m;
                session.Match.ApplyEndgameBonusCp(pid, 25m, "RACCOON_STEALTH_BONUS", now);
            }
        }

        var preMissionOrder = session.Match.GetFinalLeaderboard();
        var preMissionRank = preMissionOrder.Select((p, idx) => (p.PlayerId, Rank: idx + 1)).ToDictionary(x => x.PlayerId, x => x.Rank);
        var missionBonusMap = new Dictionary<Guid, decimal>();
        var playerCount = session.PlayerOrder.Count;
        var bodyguardCutoff = playerCount <= 5 ? 2 : 3;

        foreach (var pid in session.PlayerOrder)
        {
            var mission = session.PermanentMissions[pid];
            var role = session.PermanentRoles[pid];
            var ranks = session.PlayerRoundRanks[pid];
            bool ok;
            string note;

            switch (mission.MissionType)
            {
                case PermanentMissionType.Nemesis:
                    {
                        var myRank = preMissionRank.GetValueOrDefault(pid, playerCount);
                        var targetRank = preMissionRank.GetValueOrDefault(mission.TargetPlayerId ?? Guid.Empty, 1);
                        ok = myRank < targetRank;
                        note = ok ? $"رتبه تو (#{myRank}) بالاتر از {mission.TargetPlayerName} (#{targetRank}) شد!" : $"رتبه تو (#{myRank}) از {mission.TargetPlayerName} (#{targetRank}) بالاتر نرفت.";
                        break;
                    }
                case PermanentMissionType.SecretBodyguard:
                    {
                        var targetRank = preMissionRank.GetValueOrDefault(mission.TargetPlayerId ?? Guid.Empty, playerCount);
                        ok = targetRank <= bodyguardCutoff;
                        note = ok ? $"{mission.TargetPlayerName} با رتبه #{targetRank} جزو {bodyguardCutoff} نفر اول شد!" : $"{mission.TargetPlayerName} رتبه #{targetRank} شد (حداقل رتبه {bodyguardCutoff} لازم بود).";
                        break;
                    }
                case PermanentMissionType.Untouchable:
                    {
                        var cutoff = Math.Max(2, playerCount - 1);
                        ok = ranks.Count > 0 && ranks.All(r => r < cutoff);
                        note = ok ? "در هیچ راندی جزو ۲ نفر آخر نشدی!" : "حداقل یک راند در ۲ رتبه آخر افتادی.";
                        break;
                    }
                case PermanentMissionType.UndercoverWolf:
                    {
                        var guessed = timesGuessedCorrectly[pid];
                        ok = role.UsesCount >= 2 && guessed == 0;
                        note = ok ? $"{role.UsesCount} بار قدرت زدی و هیچ‌کس هویتت رو نفهمید!" : $"استفاده: {role.UsesCount} | لو رفتن: {guessed}";
                        break;
                    }
                case PermanentMissionType.PuppetMaster:
                    {
                        var hadFirst = ranks.Any(r => r == 1);
                        var topHalfThreshold = Math.Max(2, (playerCount + 1) / 2);
                        var topHalfCount = ranks.Count(r => r <= topHalfThreshold);
                        var needed = Math.Max(2, (ranks.Count + 1) / 2);
                        ok = hadFirst && topHalfCount >= needed;
                        note = ok ? $"حکمفرمایی کامل! ({topHalfCount} راند نیمه بالا + رتبه اول)" : $"نیمه بالا: {topHalfCount}/{needed} | رتبه اول: {(hadFirst ? "بله" : "خیر")}";
                        break;
                    }
                case PermanentMissionType.Phoenix:
                    {
                        var hadLast = ranks.Any(r => r >= playerCount);
                        var myRank = preMissionRank.GetValueOrDefault(pid, playerCount);
                        ok = hadLast && myRank <= 2;
                        note = ok ? $"کامبک افسانه‌ای! از آخر راند تا #{myRank} کل!" : $"رتبه آخر: {(hadLast ? "بله" : "خیر")} | رتبه نهایی: #{myRank}";
                        break;
                    }
                case PermanentMissionType.Invisible:
                    {
                        var hits = session.HostileTargetedCounts.GetValueOrDefault(pid);
                        ok = hits <= 1;
                        note = ok ? $"فقط {hits} بار هدف تله‌ها شدی!" : $"{hits} بار هدف تله‌ها شدی.";
                        break;
                    }
                case PermanentMissionType.RoleHunter:
                    {
                        var correct = correctGuessesByPlayer[pid];
                        ok = correct >= 2;
                        note = ok ? $"{correct} نقش مخفی را دقیق حدس زدی!" : $"فقط {correct} حدس درست (حداقل ۲ لازم بود).";
                        break;
                    }
                default:
                    ok = false;
                    note = string.Empty;
                    break;
            }

            mission.MarkEvaluated(ok, note);
            var reward = ok ? mission.Spec.RewardCp : 0m;
            missionBonusMap[pid] = reward;
            if (ok) session.Match.ApplyEndgameBonusCp(pid, reward, $"PERMANENT_MISSION_{mission.MissionType}", now, completedMission: true);
        }

        var finalBoard = session.Match.GetFinalLeaderboard();
        session.GrandRevealResults.Clear();
        for (var i = 0; i < finalBoard.Count; i++)
        {
            var mp = finalBoard[i];
            var pid = mp.PlayerId;
            var role = session.PermanentRoles[pid];
            var mission = session.PermanentMissions[pid];
            session.GrandRevealResults.Add(new GrandRevealPlayerResultDto(
                pid, mp.DisplayName, role.Role, role.Spec.CharacterKey, role.Spec.CharacterNameFa,
                role.Spec.RoleTitleFa, mission.Spec.TitleFa, mission.FormatDescription(),
                mission.IsSucceeded, missionBonusMap.GetValueOrDefault(pid), mission.EvaluationNote,
                correctGuessesByPlayer.GetValueOrDefault(pid), roleGuessBonusMap.GetValueOrDefault(pid),
                extraRoleBonusMap.GetValueOrDefault(pid), Math.Round(mp.TotalCp, 1), i + 1));
        }

        session.GrandRevealPhase = GrandRevealPhase.Completed;
        session.PhaseDeadlineUtc = null;
        session.PhaseTimerVersion++;
        session.LastUpdatedUtc = now;
        if (finalBoard.Count > 0)
            AddEventFeed(session, $"👑 قهرمان نهایی: {finalBoard[0].DisplayName} ({Math.Round(finalBoard[0].TotalCp, 1)} CP)!");
    }

    private async Task BroadcastAllPermanentRolesAsync(ActiveMatchSession session, CancellationToken ct)
    {
        List<PermanentRolePrivateDto> list;
        lock (session.SyncRoot)
        {
            list = session.PlayerOrder.Where(session.PermanentRoles.ContainsKey).Select(id => MapPermanentRolePrivate(session, id)).ToList();
        }
        foreach (var item in list) await _notifier.NotifyRolePrivateStateAsync(item, ct);
    }

    private static void AddRoleIntel(ActiveMatchSession session, Guid playerId, string text)
    {
        if (!session.RolePrivateIntel.TryGetValue(playerId, out var list))
        {
            list = [];
            session.RolePrivateIntel[playerId] = list;
        }
        list.Insert(0, text);
        if (list.Count > 12) list.RemoveAt(list.Count - 1);
    }

    private static void AddEventFeed(ActiveMatchSession session, string text)
    {
        session.MatchEventFeed.Insert(0, text);
        if (session.MatchEventFeed.Count > 18) session.MatchEventFeed.RemoveAt(session.MatchEventFeed.Count - 1);
    }
}