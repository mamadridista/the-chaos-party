using System.Text.Json;
using System.Text.Json.Serialization;
using ChaosParty.Domain.MiniGames.FakeIt;
using ChaosParty.Domain.MiniGames.WhoWould;
using ChaosParty.Domain.Social;

namespace ChaosParty.Application.Matches;

public sealed record SpyWordItem(string Word, string Category);
public sealed record FakeItPromptItem(Guid PromptId, string QuestionText, string CorrectAnswer, string Category);
public sealed record WhoWouldPromptItem(Guid PromptId, string QuestionText, string Category);
public sealed record MissionCatalogItem(string Code, MissionType Type, string Title);
public sealed record ChaosVoteCatalogItem(string Code, string Label);
public sealed record MinorityPromptItem(string Question, string OptionA, string OptionB);

public sealed class GameContentFile
{
    public List<SpyWordItem> SpyWords { get; set; } = [];
    public List<FakeItPromptItem> FakeItPrompts { get; set; } = [];
    public List<WhoWouldPromptItem> WhoWouldPrompts { get; set; } = [];
    public List<MissionCatalogItem> Missions { get; set; } = [];
    public List<ChaosVoteCatalogItem> ChaosVoteOptions { get; set; } = [];
    public List<MinorityPromptItem> MinorityPrompts { get; set; } = [];
    public List<string> ChaosCourtCases { get; set; } = [];
}

public sealed class GameContentProvider
{
    public IReadOnlyList<(string Word, string Category)> SpyWordBank { get; }
    public IReadOnlyList<FakeItPrompt> FakeItPromptBank { get; }
    public IReadOnlyList<WhoWouldPrompt> WhoWouldPromptBank { get; }
    public IReadOnlyList<(string Code, MissionType Type, string Title)> MissionCatalog { get; }
    public IReadOnlyList<(string Code, string Label)> ChaosVoteCatalog { get; }
    public IReadOnlyList<(string Question, string OptionA, string OptionB)> MinorityPromptBank { get; }
    public IReadOnlyList<string> ChaosCourtCaseBank { get; }
    public bool LoadedFromFile { get; }
    public string SourceInfo { get; }
    public string? LoadWarning { get; }

    private static readonly List<MinorityPromptItem> DefaultMinorityPrompts =
    [
        new("اگر تا آخر عمر فقط یکی از این دو تا رو بتونی بخوری:", "پیتزا 🍕", "کباب کوبیده 🍢"),
        new("کدوم ابرقدرت رو انتخاب می‌کنی؟", "نامرئی شدن 👻", "پرواز کردن 🦅"),
        new("کدوم سفر زمانی جذاب‌تره؟", "سفر به ۱۰۰ سال گذشته ⏳", "سفر به ۱۰۰ سال آینده 🚀"),
        new("توی جزیره متروکه فقط یکی رو می‌تونی ببری:", "اینترنت بی‌نهایت 📶", "تخت خواب نرم و کولر 🛏️"),
        new("کدومش برات سخت‌تره؟", "۱ ماه بدون گوشی 📱", "۱ ماه بدون حرف زدن 🤐"),
        new("پول نقد فوری یا شانس بزرگ؟", "۱ میلیارد تضمینی 💵", "۵۰٪ شانس ۱۰ میلیارد 🎲")
    ];

    private static readonly List<string> DefaultCourtCases =
    [
        "چه کسی آخرین تیکه پیتزا رو دزدکی خورده و جعبه خالی رو گذاشته تو یخچال؟",
        "چه کسی باعث شده گروه وسط سفر راه رو گم کنه و تقصیر رو انداخته گردن GPS؟",
        "چه کسی مخفیانه رمز وای‌فای خونه رو عوض کرده تا پینگ خودش خوب بشه؟",
        "چه کسی قول داده بود پول دنگ شام رو کارت‌به‌کارت کنه ولی ۳ ماهه یادش رفته؟",
        "چه کسی وسط جلسه مهم یاد یک میم افتاده و باعث شده همه از خنده منفجر بشن؟",
        "چه کسی شارژر بقیه رو برداشته و ادعا می‌کنه «مال خودم بوده از اول»؟"
    ];

    private GameContentProvider(
        GameContentFile file,
        bool loadedFromFile,
        string sourceInfo,
        string? loadWarning = null)
    {
        SpyWordBank = file.SpyWords.Select(x => (x.Word.Trim(), x.Category.Trim())).ToList();
        FakeItPromptBank = file.FakeItPrompts.Select(x => new FakeItPrompt(x.PromptId, x.QuestionText.Trim(), x.CorrectAnswer.Trim(), x.Category.Trim())).ToList();
        WhoWouldPromptBank = file.WhoWouldPrompts.Select(x => new WhoWouldPrompt(x.PromptId, x.QuestionText.Trim(), x.Category.Trim())).ToList();
        MissionCatalog = file.Missions.Select(x => (x.Code.Trim(), x.Type, x.Title.Trim())).ToList();
        ChaosVoteCatalog = file.ChaosVoteOptions
            .Select(x => x.Code.Trim() == "GOLDEN_MISSIONS"
                ? ("UNDERDOG_DOUBLE", "دو برابر شدن امتیاز نفر آخر در راند بعد (۲×)")
                : (x.Code.Trim(), x.Label.Trim()))
            .ToList();

        var validMinority = file.MinorityPrompts?
            .Where(x => x is not null && !string.IsNullOrWhiteSpace(x.Question) && !string.IsNullOrWhiteSpace(x.OptionA) && !string.IsNullOrWhiteSpace(x.OptionB))
            .ToList() ?? [];
        var minoritySrc = validMinority.Count >= 3 ? validMinority : DefaultMinorityPrompts;
        MinorityPromptBank = minoritySrc.Select(x => (x.Question.Trim(), x.OptionA.Trim(), x.OptionB.Trim())).ToList();

        var validCourt = file.ChaosCourtCases?
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .ToList() ?? [];
        ChaosCourtCaseBank = validCourt.Count >= 2 ? validCourt : DefaultCourtCases;

        LoadedFromFile = loadedFromFile;
        SourceInfo = sourceInfo;
        LoadWarning = loadWarning;
    }

    public static GameContentProvider LoadFromPaths(params string[] candidatePaths)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            Converters = { new JsonStringEnumConverter() }
        };

        var warnings = new List<string>();

        foreach (var path in candidatePaths.Where(p => !string.IsNullOrWhiteSpace(p)))
        {
            if (!File.Exists(path))
                continue;

            try
            {
                var json = File.ReadAllText(path);
                var parsed = JsonSerializer.Deserialize<GameContentFile>(json, options);
                string? validationError = null;
                if (parsed is not null && TryValidate(parsed, out validationError))
                {
                    return new GameContentProvider(
                        parsed,
                        loadedFromFile: true,
                        sourceInfo: path,
                        loadWarning: warnings.Count > 0 ? string.Join(" | ", warnings) : null);
                }

                warnings.Add($"Content file '{path}' failed validation: {validationError ?? "deserialized to null"}.");
            }
            catch (Exception ex)
            {
                warnings.Add($"Failed to load content file '{path}': {ex.Message}");
            }
        }

        return CreateDefault(
            "built-in fallback",
            warnings.Count > 0 ? string.Join(" | ", warnings) : "No valid content file was found.");
    }

    public static GameContentProvider CreateDefault(string source = "built-in default", string? loadWarning = null)
    {
        var fallback = new GameContentFile
        {
            SpyWords =
            [
                new("هواپیما", "حمل‌ونقل"),
                new("پیتزا", "غذا و نوشیدنی"),
                new("بیمارستان", "مکان‌ها"),
                new("گیتار", "موسیقی"),
                new("فوتبال", "ورزش")
            ],
            FakeItPrompts =
            [
                new(Guid.Parse("11111111-1111-1111-1111-111111111101"), "کدام حیوان با زبانش گوشش را تمیز می‌کند؟", "زرافه", "حیوانات"),
                new(Guid.Parse("11111111-1111-1111-1111-111111111102"), "سس کچاپ در قرن ۱۹ به‌عنوان داروی چه چیزی فروخته می‌شد؟", "سوءهاضمه", "تاریخ"),
                new(Guid.Parse("11111111-1111-1111-1111-111111111103"), "اختاپوس چند قلب دارد؟", "سه", "حیوانات"),
                new(Guid.Parse("11111111-1111-1111-1111-111111111104"), "کدام میوه به‌طور طبیعی کمی رادیواکتیو است؟", "موز", "علم")
            ],
            WhoWouldPrompts =
            [
                new(Guid.Parse("22222222-2222-2222-2222-222222222201"), "چه کسی وسط یک سفر دسته‌جمعی گم می‌شود؟", "سفر"),
                new(Guid.Parse("22222222-2222-2222-2222-222222222202"), "چه کسی در جزیره متروکه زودتر از همه رهبر می‌شود؟", "ماجراجویی"),
                new(Guid.Parse("22222222-2222-2222-2222-222222222203"), "چه کسی یک راز مهم را بیشتر از یک روز نمی‌تواند نگه دارد؟", "شخصیت"),
                new(Guid.Parse("22222222-2222-2222-2222-222222222204"), "چه کسی برای خرید نان می‌رود و با یک کیسه چیز بی‌ربط برمی‌گردد؟", "روزمره")
            ],
            Missions =
            [
                new("PUB_FIRST_WORD", MissionType.Public, "در شروع بحث این راند، اولین جمله را با یک سؤال شروع کن."),
                new("SOC_ALLY_BACK", MissionType.Social, "با هم‌اتحادی خودت درباره یک حدس یا سرنخ هم‌نظر شو."),
                new("SEC_FOOD_WORD", MissionType.Secret, "در صحبت یا سرنخ این راندت بی‌سروصدا اسم یک غذا را جا بده."),
                new("SEC_TOP_TWO", MissionType.Secret, "در امتیاز این راند جزو ۲ نفر اول باش.")
            ],
            ChaosVoteOptions =
            [
                new("CARD_DROP", "اهدای ۱ کارت قدرت به همه (دارای ظرفیت)"),
                new("CATCHUP_BONUS", "کمک‌امتیاز به نیمه پایین جدول (+15 CP)"),
                new("UNDERDOG_DOUBLE", "دو برابر شدن امتیاز نفر آخر در راند بعد (۲×)"),
                new("CHAOS_BONUS", "جایزه آشوب تصادفی (+20 CP به یک بازیکن)")
            ],
            MinorityPrompts = DefaultMinorityPrompts,
            ChaosCourtCases = DefaultCourtCases
        };

        return new GameContentProvider(fallback, false, source, loadWarning);
    }

    private static bool TryValidate(GameContentFile file, out string? error)
    {
        if (file.SpyWords is null || file.SpyWords.Count < 1)
        {
            error = "SpyWords must contain at least 1 item.";
            return false;
        }
        for (var i = 0; i < file.SpyWords.Count; i++)
        {
            var item = file.SpyWords[i];
            if (item is null || string.IsNullOrWhiteSpace(item.Word) || string.IsNullOrWhiteSpace(item.Category))
            {
                error = $"SpyWords[{i}] has null/empty Word or Category.";
                return false;
            }
        }

        if (file.FakeItPrompts is null || file.FakeItPrompts.Count < 3)
        {
            error = "FakeItPrompts must contain at least 3 items.";
            return false;
        }
        var fakeIds = new HashSet<Guid>();
        for (var i = 0; i < file.FakeItPrompts.Count; i++)
        {
            var item = file.FakeItPrompts[i];
            if (item is null || item.PromptId == Guid.Empty ||
                string.IsNullOrWhiteSpace(item.QuestionText) ||
                string.IsNullOrWhiteSpace(item.CorrectAnswer) ||
                string.IsNullOrWhiteSpace(item.Category))
            {
                error = $"FakeItPrompts[{i}] has invalid PromptId or empty text fields.";
                return false;
            }
            if (!fakeIds.Add(item.PromptId))
            {
                error = $"FakeItPrompts[{i}] has duplicate PromptId '{item.PromptId}'.";
                return false;
            }
        }

        if (file.WhoWouldPrompts is null || file.WhoWouldPrompts.Count < 3)
        {
            error = "WhoWouldPrompts must contain at least 3 items.";
            return false;
        }
        var wwIds = new HashSet<Guid>();
        for (var i = 0; i < file.WhoWouldPrompts.Count; i++)
        {
            var item = file.WhoWouldPrompts[i];
            if (item is null || item.PromptId == Guid.Empty ||
                string.IsNullOrWhiteSpace(item.QuestionText) ||
                string.IsNullOrWhiteSpace(item.Category))
            {
                error = $"WhoWouldPrompts[{i}] has invalid PromptId or empty text fields.";
                return false;
            }
            if (!wwIds.Add(item.PromptId))
            {
                error = $"WhoWouldPrompts[{i}] has duplicate PromptId '{item.PromptId}'.";
                return false;
            }
        }

        if (file.Missions is null || file.Missions.Count < 4)
        {
            error = "Missions must contain at least 4 items.";
            return false;
        }
        var missionCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < file.Missions.Count; i++)
        {
            var item = file.Missions[i];
            if (item is null || string.IsNullOrWhiteSpace(item.Code) ||
                string.IsNullOrWhiteSpace(item.Title) || !Enum.IsDefined(item.Type))
            {
                error = $"Missions[{i}] has invalid Code, Title, or MissionType.";
                return false;
            }
            if (!missionCodes.Add(item.Code.Trim()))
            {
                error = $"Missions[{i}] has duplicate Code '{item.Code}'.";
                return false;
            }
        }

        if (file.ChaosVoteOptions is null || file.ChaosVoteOptions.Count < 2)
        {
            error = "ChaosVoteOptions must contain at least 2 items.";
            return false;
        }
        var voteCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < file.ChaosVoteOptions.Count; i++)
        {
            var item = file.ChaosVoteOptions[i];
            if (item is null || string.IsNullOrWhiteSpace(item.Code) || string.IsNullOrWhiteSpace(item.Label))
            {
                error = $"ChaosVoteOptions[{i}] has null/empty Code or Label.";
                return false;
            }
            if (!voteCodes.Add(item.Code.Trim()))
            {
                error = $"ChaosVoteOptions[{i}] has duplicate Code '{item.Code}'.";
                return false;
            }
        }

        error = null;
        return true;
    }
}