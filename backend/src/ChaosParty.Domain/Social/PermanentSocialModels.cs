namespace ChaosParty.Domain.Social;

public enum PermanentCharacterRole
{
    DetectiveCat = 1,
    ChaosFox = 2,
    TricksterBunny = 3,
    CoolBear = 4,
    WiseOwl = 5,
    MaskedRaccoon = 6,
    BossLion = 7,
    SecretPenguin = 8,
    PartyMonkey = 9,
    DramaLlama = 10
}

public enum PermanentMissionType
{
    Nemesis = 1,
    SecretBodyguard = 2,
    Untouchable = 3,
    UndercoverWolf = 4,
    PuppetMaster = 5,
    Phoenix = 6,
    Invisible = 7,
    RoleHunter = 8
}

public enum ShowTwistType
{
    Normal = 0,
    GoldenRound = 1,
    SpeedRound = 2,
    BlindLeaderboard = 3
}

public enum GrandRevealPhase
{
    NotStarted = 0,
    RoleGuessing = 1,
    Completed = 2
}

public sealed record CharacterRoleSpec(
    PermanentCharacterRole Role,
    string CharacterKey,
    string CharacterNameFa,
    string RoleTitleFa,
    string PowerCode,
    string PowerNameFa,
    string PowerDescriptionFa,
    string PassiveNameFa,
    string PassiveDescriptionFa,
    int MaxUses,
    bool RequiresTarget,
    bool CanTargetSelf);

public sealed record PermanentMissionSpec(
    PermanentMissionType Type,
    string TitleFa,
    string DescriptionTemplateFa,
    decimal RewardCp,
    bool RequiresTargetPlayer);

public sealed class AssignedPermanentRole
{
    public Guid PlayerId { get; }
    public PermanentCharacterRole Role { get; }
    public CharacterRoleSpec Spec { get; }
    public int UsesRemaining { get; private set; }
    public int UsesCount { get; private set; }
    public int LastUsedRound { get; private set; }

    public AssignedPermanentRole(Guid playerId, PermanentCharacterRole role)
    {
        PlayerId = playerId;
        Role = role;
        Spec = PermanentSocialCatalog.GetRoleSpec(role);
        UsesRemaining = Spec.MaxUses;
    }

    public bool CanUseInRound(int roundNumber) =>
        UsesRemaining > 0 && LastUsedRound != roundNumber;

    public void ConsumeUse(int roundNumber)
    {
        UsesRemaining = Math.Max(0, UsesRemaining - 1);
        UsesCount++;
        LastUsedRound = roundNumber;
    }
}

public sealed class AssignedPermanentMission
{
    public Guid PlayerId { get; }
    public PermanentMissionType MissionType { get; }
    public PermanentMissionSpec Spec { get; }
    public Guid? TargetPlayerId { get; }
    public string TargetPlayerName { get; }
    public bool IsEvaluated { get; private set; }
    public bool IsSucceeded { get; private set; }
    public string EvaluationNote { get; private set; } = string.Empty;

    public AssignedPermanentMission(
        Guid playerId,
        PermanentMissionType missionType,
        Guid? targetPlayerId = null,
        string targetPlayerName = "")
    {
        PlayerId = playerId;
        MissionType = missionType;
        Spec = PermanentSocialCatalog.GetMissionSpec(missionType);
        TargetPlayerId = targetPlayerId;
        TargetPlayerName = targetPlayerName;
    }

    public string FormatDescription() =>
        Spec.DescriptionTemplateFa.Replace("{TARGET}", TargetPlayerName);

    public void MarkEvaluated(bool succeeded, string note)
    {
        IsEvaluated = true;
        IsSucceeded = succeeded;
        EvaluationNote = note;
    }
}

public static class PermanentSocialCatalog
{
    public static readonly IReadOnlyList<CharacterRoleSpec> AllRoles =
    [
        new(
            PermanentCharacterRole.DetectiveCat,
            "detective_cat",
            "کارآگاه گربه",
            "بازرس (Inspector)",
            "INSPECT_PLAYER",
            "ذره‌بین بازرس",
            "هویت نقش واقعی و نوع مأموریت مخفی یک بازیکن را به‌طور محرمانه افشا کن.",
            "حس ششم کارآگاه",
            "در مراسم افشای پایانی، هر حدس درستِ نقش به‌جای ۱۵ CP، برابر ۲۵ CP جایزه دارد.",
            MaxUses: 3,
            RequiresTarget: true,
            CanTargetSelf: false),

        new(
            PermanentCharacterRole.ChaosFox,
            "chaos_fox",
            "روباه آشوب",
            "کلاهبردار (Trickster)",
            "SWAP_ROUND_SCORE",
            "تله تعویض امتیاز",
            "روی یک بازیکن قفل کن؛ پایان این راند اگر امتیاز راندش از تو بیشتر بود (و سپر نداشت)، امتیازت با او جابه‌جا می‌شود!",
            "لبخند بلوف",
            "هر زمان در یک راند امتیاز بیشتری از هدفِ قفل‌شده‌ات بگیری، +۱۰ CP جایزه فریب می‌گیری.",
            MaxUses: 2,
            RequiresTarget: true,
            CanTargetSelf: false),

        new(
            PermanentCharacterRole.TricksterBunny,
            "trickster_bunny",
            "بانی شیاد",
            "قمارباز (Gambler)",
            "BET_ROUND_WINNER",
            "شرط‌بندی روی برنده راند",
            "قبل از پایان راند روی برنده این راند شرط ببند (خودت یا دیگران)؛ اگر درست بود +۴۰ CP می‌بری!",
            "دست خوش‌شانس",
            "هر شرط‌بندی درست متوالی +۱۰ CP جایزه اضافه می‌دهد.",
            MaxUses: 3,
            RequiresTarget: true,
            CanTargetSelf: true),

        new(
            PermanentCharacterRole.CoolBear,
            "cool_bear",
            "خرس گنگ",
            "محافظ (Guardian)",
            "SHIELD_PLAYER",
            "سپر پولادین",
            "روی خودت یا یک بازیکن سپر بگذار؛ در این راند از دزدی و تعویض امتیاز در امان است و حداقل ۴۰ CP می‌گیرد.",
            "رفاقت سنگین",
            "اگر بازیکنی که روی او سپر گذاشته‌ای در این راند جزو ۲ نفر اول شود، تو هم +۲۰ CP جایزه همکاری می‌گیری.",
            MaxUses: 3,
            RequiresTarget: true,
            CanTargetSelf: true),

        new(
            PermanentCharacterRole.WiseOwl,
            "wise_owl",
            "جغد فیلسوف",
            "استراتژیست (Oracle)",
            "REROLL_NEXT_GAME",
            "تغییر مینی‌گیم راند بعد",
            "مینی‌گیم راند بعدی را می‌بینی و می‌توانی آن را با یک بازی تصادفی جدید از گردونه جایگزین کنی!",
            "ثبات استراتژیک",
            "در هر راندی که جزو ۳ نفر اول آن راند شوی، +۱۰٪ امتیاز اضافه می‌گیری.",
            MaxUses: 2,
            RequiresTarget: false,
            CanTargetSelf: false),

        new(
            PermanentCharacterRole.MaskedRaccoon,
            "masked_raccoon",
            "راکون نقاب‌دار",
            "جیب‌بر (Pickpocket)",
            "PICKPOCKET_LEADER",
            "جیب‌بری از نفر اول راند",
            "پایان این راند ۲۰٪ از امتیاز همین راندِ نفر اول راند را (اگر سپر نداشته باشد) مخفیانه می‌دزدی!",
            "ردپای نامرئی",
            "اگر در مراسم افشای پایانی هیچ‌کس نقش واقعی تو را حدس نزند، +۲۵ CP جایزه مخفی‌کاری می‌گیری.",
            MaxUses: 2,
            RequiresTarget: false,
            CanTargetSelf: false),

        new(
            PermanentCharacterRole.BossLion,
            "boss_lion",
            "شیر لیدر",
            "پادشاه (Boss)",
            "ROYAL_DECREE",
            "فرمان سلطنتی",
            "در این راند فرمان سلطنتی صادر کن (+۲۰ CP قدرت رهبری و سپر در برابر هدف داغ).",
            "مالیات تاج",
            "پایان هر راندی که در رتبه ۱ کل جدول باشی، +۱۰ CP مالیات تاج می‌گیری!",
            MaxUses: 3,
            RequiresTarget: false,
            CanTargetSelf: false),

        new(
            PermanentCharacterRole.SecretPenguin,
            "secret_penguin",
            "پنگوئن مخفی",
            "مأمور دوچهره (Double Agent)",
            "COVERT_COPY",
            "عملیات مخفی و کپی اطلاعات",
            "یک بازیکن را رصد کن: اطلاعات نقشش را می‌بینی و +۲۵ CP پاداش عملیات مخفی می‌گیری!",
            "سلاح کامبک فینال",
            "اگر پیش از راند فینال در نیمه پایین جدول باشی، امتیاز راند فینال تو ۱.۵ برابر می‌شود!",
            MaxUses: 2,
            RequiresTarget: true,
            CanTargetSelf: false),

        new(
            PermanentCharacterRole.PartyMonkey,
            "party_monkey",
            "میمون پارتی",
            "شریک پارتی (Party Maker)",
            "PARTY_LINK",
            "لینک پارتی",
            "یک بازیکن را شریک این راند کن؛ پایان راند امتیازتان جمع و مساوی تقسیم می‌شود و هر دو +۱۰ CP بونوس پارتی می‌گیرید!",
            "تب هیجان (Party Streak)",
            "هر زمان ۲ راند پشت‌سرهم جزو نیمه بالای راند باشی، وارد تب پارتی می‌شوی و راند بعدی +۱۵ CP بونوس انرژی می‌گیری!",
            MaxUses: 2,
            RequiresTarget: true,
            CanTargetSelf: false),

        new(
            PermanentCharacterRole.DramaLlama,
            "drama_llama",
            "لاما دراماتیک",
            "شایعه‌ساز (Instigator)",
            "MARK_HOT_TARGET",
            "علامت‌گذاری هدف داغ",
            "یک بازیکن را «🔥 هدف داغ» راند کن! هرکس از او امتیاز بیشتری بگیرد +۱۰ CP می‌گیرد و تو بابت هر نفر +۱۵ CP پورسانت درام می‌بری!",
            "بقا در حاشیه",
            "هر راندی که خودت توسط قدرت‌های تهاجمی هدف قرار نگیری، +۱۰ CP جایزه بقا می‌گیری.",
            MaxUses: 3,
            RequiresTarget: true,
            CanTargetSelf: false)
    ];

    public static readonly IReadOnlyList<PermanentMissionSpec> AllMissions =
    [
        new(
            PermanentMissionType.Nemesis,
            "دشمن خونی (Nemesis)",
            "در پایان کل مسابقه، رتبه تو باید بالاتر از «{TARGET}» باشد!",
            RewardCp: 80m,
            RequiresTargetPlayer: true),

        new(
            PermanentMissionType.SecretBodyguard,
            "فرشته نگهبان (Secret Bodyguard)",
            "«{TARGET}» (که خودش خبر ندارد!) باید در پایان مسابقه جزو ۳ نفر اول جدول باشد.",
            RewardCp: 80m,
            RequiresTargetPlayer: true),

        new(
            PermanentMissionType.Untouchable,
            "بی‌سقوط (Untouchable)",
            "در هیچ‌کدام از راندهای کل مسابقه جزو ۲ رتبه آخر آن راند قرار نگیر!",
            RewardCp: 75m,
            RequiresTargetPlayer: false),

        new(
            PermanentMissionType.UndercoverWolf,
            "گرگ در لباس میش (Undercover Wolf)",
            "حداقل ۲ بار از قدرت نقشت استفاده کن، اما در مراسم افشای پایانی هیچ‌کس نقش واقعی تو را درست حدس نزند!",
            RewardCp: 85m,
            RequiresTargetPlayer: false),

        new(
            PermanentMissionType.PuppetMaster,
            "مغز متفکر (Puppet Master)",
            "حداقل در ۱ راند رتبه اول شوی و حداقل در نصف راندها جزو نیمه بالای جدول آن راند باشی.",
            RewardCp: 75m,
            RequiresTargetPlayer: false),

        new(
            PermanentMissionType.Phoenix,
            "کامبک افسانه‌ای (Phoenix)",
            "حداقل در ۱ راند آخر شو، اما در نهایت جزو ۲ نفر اول کل جدول مسابقه قرار بگیر!",
            RewardCp: 95m,
            RequiresTargetPlayer: false),

        new(
            PermanentMissionType.Invisible,
            "بی‌خطر و مظلوم (Invisible)",
            "در کل مسابقه حداکثر ۱ بار توسط قدرت‌های تهاجمی یا «هدف داغ» انتخاب شوی.",
            RewardCp: 70m,
            RequiresTargetPlayer: false),

        new(
            PermanentMissionType.RoleHunter,
            "مچ‌گیر (Role Hunter)",
            "در مراسم افشای پایانی، نقش واقعی حداقل ۲ بازیکن دیگر را درست حدس بزن!",
            RewardCp: 80m,
            RequiresTargetPlayer: false)
    ];

    public static CharacterRoleSpec GetRoleSpec(PermanentCharacterRole role) =>
        AllRoles.First(r => r.Role == role);

    public static PermanentMissionSpec GetMissionSpec(PermanentMissionType mission) =>
        AllMissions.First(m => m.Type == mission);

    public static string GetTwistLabel(ShowTwistType twist) => twist switch
    {
        ShowTwistType.GoldenRound => "✨ راند طلایی (امتیاز ۱.۵ برابر!)",
        ShowTwistType.SpeedRound => "⚡ راند سرعتی (زمان کمتر + ۱۵ CP سرعت)",
        ShowTwistType.BlindLeaderboard => "🙈 راند مرموز (جدول امتیاز مخفی!)",
        _ => "عادی"
    };
}
