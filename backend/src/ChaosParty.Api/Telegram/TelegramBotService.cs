using System.Text.Json;
using ChaosParty.Domain.Social;

namespace ChaosParty.Api.Telegram;

public sealed class TelegramBotService : BackgroundService
{
    private readonly string? _token;
    private readonly string? _appUrl;
    private readonly ILogger<TelegramBotService> _logger;
    private readonly HttpClient _http = new();
    private string _botName = "";

    public TelegramBotService(IConfiguration config, ILogger<TelegramBotService> logger)
    {
        _token = config["Telegram:BotToken"]?.Trim();
        _appUrl = config["Telegram:MiniAppUrl"]?.Trim();
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_token) || string.IsNullOrWhiteSpace(_appUrl))
        {
            _logger.LogWarning("Telegram bot disabled: BotToken or MiniAppUrl is missing.");
            return;
        }

        var ready = false;
        long offset = 0;

        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (!ready)
                {
                    await SetupAsync(ct);
                    ready = true;
                }

                var updates = await CallAsync("getUpdates",
                    new { offset, timeout = 30, allowed_updates = new[] { "message", "callback_query" } }, ct);

                foreach (var update in updates.EnumerateArray())
                {
                    offset = update.GetProperty("update_id").GetInt64() + 1;
                    try { await HandleAsync(update, ct); }
                    catch (Exception ex) when (!ct.IsCancellationRequested)
                    {
                        _logger.LogWarning("Telegram update failed: {Error}", ex.Message);
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                _logger.LogWarning("Telegram polling failed: {Error}", ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
        }
    }

    private async Task SetupAsync(CancellationToken ct)
    {
        var me = await CallAsync("getMe", new { }, ct);
        _botName = me.GetProperty("username").GetString()!;

        await CallAsync("deleteWebhook", new { }, ct);
        await CallAsync("setMyCommands", new
        {
            commands = new[]
            {
                new { command = "start", description = "شروع بازی" },
                new { command = "games", description = "آموزش مینی‌گیم‌ها" },
                new { command = "roles", description = "راهنمای نقش‌ها" },
                new { command = "missions", description = "مأموریت‌ها" },
                new { command = "help", description = "راهنما و قوانین" }
            }
        }, ct);
        await CallAsync("setChatMenuButton", new
        {
            menu_button = new { type = "web_app", text = "🎮 بازی", web_app = new { url = _appUrl } }
        }, ct);
    }

    private async Task<JsonElement> CallAsync(string method, object body, CancellationToken ct)
    {
        using var response = await _http.PostAsJsonAsync(
            $"https://api.telegram.org/bot{_token}/{method}", body, ct);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        if (!json.GetProperty("ok").GetBoolean())
            throw new InvalidOperationException($"{method}: {json.GetProperty("description").GetString()}");

        return json.GetProperty("result").Clone();
    }

    private async Task HandleAsync(JsonElement update, CancellationToken ct)
    {
        if (update.TryGetProperty("callback_query", out var query))
        {
            await CallAsync("answerCallbackQuery",
                new { callback_query_id = query.GetProperty("id").GetString() }, ct);

            if (!query.TryGetProperty("message", out var old)) return;
            var chat = old.GetProperty("chat");
            var (text, keyboard) = Page(query.GetProperty("data").GetString()!, IsPrivate(chat));

            await CallAsync("editMessageText", new
            {
                chat_id = chat.GetProperty("id").GetInt64(),
                message_id = old.GetProperty("message_id").GetInt64(),
                text,
                reply_markup = keyboard
            }, ct);
            return;
        }

        if (!update.TryGetProperty("message", out var message) ||
            !message.TryGetProperty("text", out var textElement)) return;

        var parts = textElement.GetString()!.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !parts[0].StartsWith('/')) return;

        var command = parts[0][1..].Split('@');
        if (command.Length > 1 && !command[1].Equals(_botName, StringComparison.OrdinalIgnoreCase)) return;

        var key = command[0].ToLowerInvariant() switch
        {
            "start" => "home",
            "games" => "games",
            "roles" => "roles1",
            "missions" => "missions",
            "help" => "help",
            _ => null
        };
        if (key is null) return;

        var target = message.GetProperty("chat");
        var page = Page(key, IsPrivate(target));
        await CallAsync("sendMessage", new
        {
            chat_id = target.GetProperty("id").GetInt64(),
            text = page.Text,
            reply_markup = page.Keyboard
        }, ct);
    }

    private static bool IsPrivate(JsonElement chat) => chat.GetProperty("type").GetString() == "private";

    private static object Button(string text, string data) => new { text, callback_data = data };

    private (string Text, object Keyboard) Page(string key, bool isPrivate)
    {
        var rows = new List<object[]>();
        string text;

        if (key == "home")
        {
            text = "🎉 به CHAOS PARTY خوش اومدی!\n\n" +
                   "بازی گروهی برای ۴ تا ۱۰ نفر. یک نفر اتاق می‌سازه، بقیه با کد وارد می‌شن، " +
                   "همه «آماده‌ام» می‌زنن و میزبان بازی رو شروع می‌کنه.";

            // دکمه‌ی web_app فقط در چت خصوصی مجاز است
            rows.Add(isPrivate
                ? [new { text = "🎮 ورود به بازی", web_app = new { url = _appUrl } }]
                : [new { text = "🎮 ورود به بازی", url = $"https://t.me/{_botName}?start=play" }]);
            rows.Add([Button("🕹 آموزش مینی‌گیم‌ها", "games")]);
            rows.Add([Button("🎭 نقش‌ها", "roles1"), Button("🎯 مأموریت‌ها", "missions")]);
            rows.Add([Button("📜 راهنما و قوانین", "help")]);
            return (text, new { inline_keyboard = rows });
        }

        if (key == "games")
        {
            text = "کدوم مینی‌گیم رو یاد بگیریم؟";
            foreach (var pair in Games.Select((g, i) => (g, i)).Chunk(2))
                rows.Add(pair.Select(x => Button(x.g.Title, $"g{x.i}")).ToArray());
        }
        else if (key.StartsWith('g') && int.TryParse(key[1..], out var index) && index >= 0 && index < Games.Length)
        {
            text = $"{Games[index].Title}\n\n{Games[index].Guide}";
            rows.Add([Button("⬅️ فهرست بازی‌ها", "games")]);
        }
        else if (key is "roles1" or "roles2")
        {
            var roles = PermanentSocialCatalog.AllRoles.Skip(key == "roles1" ? 0 : 5).Take(5);
            text = "🎭 نقش‌ها (فقط در حالت چندرانده)\n\n" + string.Join("\n\n", roles.Select(r =>
                $"▫️ {r.CharacterNameFa} | {r.RoleTitleFa}\n" +
                $"قدرت ({r.MaxUses} بار): {r.PowerDescriptionFa}\n" +
                $"ویژگی دائمی: {r.PassiveDescriptionFa}"));
            rows.Add([key == "roles1" ? Button("صفحه بعد ⬅️", "roles2") : Button("➡️ صفحه قبل", "roles1")]);
        }
        else if (key == "missions")
        {
            text = "🎯 مأموریت‌های مخفی (فقط در حالت چندرانده؛ پایان مسابقه بررسی می‌شن)\n\n" +
                   string.Join("\n\n", PermanentSocialCatalog.AllMissions.Select(m =>
                       $"▫️ {m.TitleFa} (+{m.RewardCp} CP)\n" +
                       m.DescriptionTemplateFa.Replace("{TARGET}", "بازیکن هدف")));
        }
        else
        {
            text = Help;
        }

        rows.Add([Button("🏠 منوی اصلی", "home")]);
        return (text, new { inline_keyboard = rows });
    }

    private const string Help =
        "📜 راهنما و قوانین\n\n" +
        "• تک‌بازی: فقط یک مینی‌گیم.\n" +
        "• چندرانده: ۴ تا ۱۰ راند با نقش، مأموریت، کارت و اتحاد.\n" +
        "• CP امتیاز کل مسابقه است و بیشتر بر اساس رتبه‌ی هر راند داده می‌شه.\n\n" +
        "🤝 اتحاد و خیانت: هر راند اتحاد خودکار ساخته می‌شه. اتحاد بدون خیانت +۱۵ CP. " +
        "هر نفر در کل مسابقه یک بار می‌تونه خیانت کنه: خودش +۳۰ و هدف −۱۵.\n\n" +
        "🃏 کارت‌ها: سپر، ارتقای رتبه، ذره‌بین، سرقت. هر راند حداکثر یک کارت.\n" +
        "⚠️ کارت و خیانت رو وسط راند استفاده کن، نه بعد از اعلام امتیازها.\n\n" +
        "🎭 افشای بزرگ: آخر مسابقه نقش بقیه رو حدس بزن و امتیاز بگیر.\n\n" +
        "📶 اگه اتصالت قطع شد، مینی‌اپ رو دوباره باز کن.";

    private static readonly (string Title, string Guide)[] Games =
    [
        ("🕵️ جاسوس", "همه جز جاسوس کلمه رو می‌دونن. سه دور سرنخ بدید، بعد رأی بدید. اگه جاسوس لو بره، با حدس درست کلمه هنوز می‌بره."),
        ("🎭 بلوف بساز", "برای هر سؤال یک جواب جعلی بنویس، بعد جواب واقعی رو پیدا کن. هم حدس درست امتیاز داره، هم گول زدن بقیه."),
        ("👉 کی بیشتر؟", "به کسی رأی بده که فکر می‌کنی بقیه هم انتخابش می‌کنن. هم‌رأیی با جمع امتیاز داره."),
        ("🤝 تقسیم یا دزدی", "هر دو تقسیم: ۵۵. یکی بدزده: دزد ۹۵ و قربانی ۱۵. همه بدزدن: صفر."),
        ("💣 بمب ساعتی", "بمب رو سریع پاس بده؛ هر پاس +۱۵. اگه دست تو منفجر بشه −۲۵ و بقیه +۳۵."),
        ("🔨 حراج", "۱۰۰ ژتون داری و سه صندوق. مخفی پیشنهاد بده. ژتون‌های باقی‌مانده هم کمی امتیاز دارن. بعضی صندوق‌ها تله‌ان."),
        ("🤠 کلانتر", "بار قانونی +۴۰ یا قاچاق +۸۵. کلانتر تا دو نفر رو می‌گرده: قاچاقچیِ لو رفته صفر، بی‌گناهِ گشته‌شده +۷۰."),
        ("⚖️ تله اکثریت", "دو گزینه؛ گروهِ کم‌تعدادتر ۶۰ امتیاز می‌گیره. مساوی یا اتفاق‌نظر: ۱۵."),
        ("👨‍⚖️ دادگاه", "دو متهم دفاعیه می‌نویسن و بقیه رأی می‌دن چه کسی تبرئه بشه."),
        ("🏦 سرقت بانک", "هر مرحله غنیمت و خطر پلیس بیشتر می‌شه. به‌موقع فرار کن، وگرنه دست خالی می‌مونی."),
        ("🔫 دوئل", "غارت کن (اگه تیر نخوری سهم ۱۵۰ امتیاز)، سپر بگیر یا به کسی شلیک کن."),
        ("🏴‍☠️ دزدان دریایی", "کاپیتان ۱۰۰ سکه رو تقسیم می‌کنه. اگه شورشی‌ها بیشتر از موافق‌ها باشن، کاپیتان صفر می‌گیره."),
        ("🎁 تعویض مرموز", "فقط داخل صندوق خودت رو می‌بینی. در نوبتت نگهش دار یا با یکی عوض کن."),
        ("🍷 جام زهر", "میزبان جام می‌چینه و بلوف می‌زنه. چشنده می‌نوشه یا جام‌ها رو عوض می‌کنه."),
        ("🛗 آسانسور", "بمون یا بپر. ظرفیت دو نفر کمتر از تعداد بازیکن‌هاست؛ اگه زیاد بمونن، همه‌ی مونده‌ها صفر می‌گیرن.")
    ];
}