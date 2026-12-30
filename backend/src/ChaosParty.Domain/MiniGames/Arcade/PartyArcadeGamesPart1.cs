using ChaosParty.Domain.Exceptions;

namespace ChaosParty.Domain.MiniGames.Arcade;

// =========================================================================
// 4. Split or Steal (دوراهی طمع)
// =========================================================================
public sealed class SplitOrStealGame : IPartyArcadeGame
{
    public ArcadeGameKind Kind => ArcadeGameKind.SplitOrSteal;
    public bool IsCompleted => _phase == "COMPLETED";

    private readonly IReadOnlyList<Guid> _players;
    private readonly IReadOnlyDictionary<Guid, string> _names;
    private readonly Random _rng;
    private readonly HashSet<Guid> _activePlayers;
    private readonly HashSet<Guid> _participatedPlayers = [];
    private readonly Dictionary<Guid, decimal> _scores = [];
    private readonly List<List<Guid>> _groups = [];
    private readonly Dictionary<Guid, string> _choices = [];
    private readonly List<string> _highlights = [];

    private int _subRound = 1;
    private const int TotalSubRounds = 2;
    private string _phase = "CHOOSE"; // CHOOSE -> REVEAL -> COMPLETED

    public SplitOrStealGame(IReadOnlyList<Guid> players, IReadOnlyDictionary<Guid, string> names, int seed)
    {
        _players = players;
        _names = names;
        _rng = new Random(seed);
        _activePlayers = [.. players];
        foreach (var p in players) _scores[p] = 0m;
        BuildGroups();
    }

    private void BuildGroups()
    {
        _groups.Clear();
        _choices.Clear();
        var shuffled = _players.OrderBy(_ => _rng.Next()).ToList();
        var i = 0;
        while (i < shuffled.Count)
        {
            if (shuffled.Count - i == 3)
            {
                _groups.Add([shuffled[i], shuffled[i + 1], shuffled[i + 2]]);
                break;
            }
            _groups.Add([shuffled[i], shuffled[i + 1]]);
            i += 2;
        }
    }

    public (int? Seconds, string? Label) GetCurrentPhaseTimer() => _phase switch
    {
        "CHOOSE" => (30, "مذاکره و انتخاب تقسیم یا دزدی"),
        "REVEAL" => (10, "نمایش نتیجه دوراهی"),
        _ => (null, null)
    };

    public void SubmitAction(ArcadeActionInput input)
    {
        if (_phase != "CHOOSE")
            throw new DomainException("الان زمان انتخاب نیست.");
        if (!_scores.ContainsKey(input.PlayerId))
            throw new DomainException("بازیکن در این بازی نیست.");
        if (input.Choice is not ("SPLIT" or "STEAL"))
            throw new DomainException("انتخاب باید تقسیم (SPLIT) یا دزدی (STEAL) باشد.");

        _choices[input.PlayerId] = input.Choice;
        _participatedPlayers.Add(input.PlayerId);
        if (_activePlayers.Count > 0 && _activePlayers.All(_choices.ContainsKey))
            ResolveCurrentRound();
    }

    public void SetActivePlayers(IReadOnlyCollection<Guid> activePlayerIds)
    {
        _activePlayers.Clear();
        foreach (var id in activePlayerIds.Where(_scores.ContainsKey)) _activePlayers.Add(id);
        if (_phase == "CHOOSE" && _activePlayers.Count > 0 && _activePlayers.All(_choices.ContainsKey))
            ResolveCurrentRound();
    }

    public void AdvanceByHost()
    {
        if (_phase == "CHOOSE")
        {
            ResolveCurrentRound();
            return;
        }
        if (_phase == "REVEAL")
        {
            if (_subRound < TotalSubRounds)
            {
                _subRound++;
                _phase = "CHOOSE";
                BuildGroups();
            }
            else
            {
                _phase = "COMPLETED";
            }
        }
    }

    public void ForceTimeoutAdvance() => AdvanceByHost();

    private void ResolveCurrentRound()
    {
        _highlights.Clear();
        foreach (var group in _groups)
        {
            var splitters = group.Where(id => _choices.GetValueOrDefault(id, "SPLIT") == "SPLIT").ToList();
            var stealers = group.Where(id => _choices.GetValueOrDefault(id, "SPLIT") == "STEAL").ToList();
            var groupText = string.Join(" و ", group.Select(id => _names[id]));
            var subject = group.Count == 2 ? "هر دو" : "همه";

            if (stealers.Count == 0)
            {
                foreach (var id in group) _scores[id] += 55m;
                _highlights.Add($"🤝 {groupText}: {subject} به هم اعتماد کردند! (+55 برای همه)");
            }
            else if (splitters.Count == 0)
            {
                _highlights.Add($"💥 {groupText}: {subject} قصد دزدی داشتند! صندوق منفجر شد (0 امتیاز).");
            }
            else
            {
                var share = Math.Round(95m / stealers.Count, 1);
                foreach (var id in stealers) _scores[id] += share;
                foreach (var id in splitters) _scores[id] += 15m;
                var thiefNames = string.Join("، ", stealers.Select(id => _names[id]));
                var victimNames = string.Join("، ", splitters.Select(id => _names[id]));
                _highlights.Add($"🗡️ {thiefNames} صندوق رو از {victimNames} دزدید! (+{share} برای دزد، +15 خسارت اعتماد)");
            }
        }
        _phase = "REVEAL";
    }

    public ArcadePublicSnapshot GetPublicSnapshot() => new(
        Kind,
        "🤝 دوراهی طمع (Split or Steal)",
        "با هم‌گروهی‌ات مذاکره کن... بهش اعتماد می‌کنی یا همه‌چیز رو می‌دزدی؟",
        _phase,
        _phase == "CHOOSE" ? "زمان مذاکره و انتخاب مخفی" : _phase == "REVEAL" ? "نتیجه دوراهی" : "پایان مینی‌گیم",
        _subRound,
        TotalSubRounds,
        IsCompleted,
        !IsCompleted,
        _phase == "CHOOSE" ? "بستن انتخاب‌ها و افشا 🔥" : (_subRound < TotalSubRounds ? "دور بعدی دوراهی ⏭" : "پایان بازی و محاسبه امتیاز 🏆"),
        _phase == "CHOOSE" ? $"دور {_subRound}: زمان تصمیم مخفی (تقسیم یا دزدی)!" : "نتیجه اعتماد و خیانت‌ها:", "همه تقسیم = ۵۵ | دزدی در برابر تقسیم = ۹۵ دزد و ۱۵ قربانی | همه دزدی = ۰!",
        _choices.Count,
        _players.Count,
        "تعداد انتخاب‌های ثبت‌شده",
        _players,
        _choices.Keys.ToList(),
        [],
        _groups.Select((g, idx) => new ArcadePairInfo($"میز {idx + 1}", g)).ToList(),
        [],
        _highlights.ToList(),
        new Dictionary<Guid, decimal>(_scores));

    public ArcadePrivateSnapshot GetPrivateSnapshot(Guid playerId)
    {
        var myGroup = _groups.FirstOrDefault(g => g.Contains(playerId)) ?? [];
        var partners = myGroup.Where(id => id != playerId).Select(id => _names[id]).ToList();
        var sub = _choices.TryGetValue(playerId, out var c)
            ? (c == "SPLIT" ? "🤝 تقسیم (SPLIT)" : "🗡️ دزدی (STEAL)")
            : null;

        return new(
            playerId,
            $"هم‌میزی تو: {string.Join(" و ", partners)}",
            "تصمیم مخفی تو",
            "می‌تونی قول تقسیم بدی و لحظه آخر بدزدی... اما اگر او هم بدزدد هر دو ۰ می‌گیرید!",
            _phase == "CHOOSE",
            "انتخاب مخفی خود را بزن:",
            "CHOICE",
            null,
            null,
            null,
            [
                new("SPLIT", "🤝 تقسیم منصفانه", "اگر او هم تقسیم بزند +55، اگر بدزدد +15 خسارت اعتماد", "success"),
                new("STEAL", "🗡️ دزدی کل صندوق!", "اگر او تقسیم بزند +95؛ ولی اگر او هم بدزدد 0!", "danger")
            ],
            [],
            sub);
    }

    public IReadOnlyDictionary<Guid, decimal?> GetFinalRawScores() =>
        _players.ToDictionary(id => id, id => _participatedPlayers.Contains(id) ? (decimal?)_scores[id] : null);
}

// =========================================================================
// 5. Hot Potato (بمب ساعتی)
// =========================================================================
public sealed class HotPotatoGame : IPartyArcadeGame
{
    public ArcadeGameKind Kind => ArcadeGameKind.HotPotato;
    public bool IsCompleted => _phase == "COMPLETED";

    private static readonly (string Question, string[] Options)[] QuickPrompts =
    [
        ("یک دلیل سریع بگو چرا باید زنده بمونی و بمب رو پاس بده!", ["من بی‌گناهم! 😇", "پشتم بهت گرمه 🤝", "بگیر مال خودت! 😈"]),
        ("بمب داره سوت می‌کشه! با چه ترفندی پاسش می‌دی؟", ["پاس سریع ⚡", "پرتاب از پشت 🎯", "با لبخند هدیه بده 🎁"]),
        ("فیتیله کوتاه شده! کی بیشتر از همه حواسش پرته؟", ["شکار نفر اول 👑", "انتقام از رقیب 🗡️", "پرتاب رندوم 🎲"]),
        ("بمب داغه! کدوم حرکت رو می‌زنی؟", ["بلوف خونسرد 😎", "فریاد آشوب 🔥", "پاس مخفیانه 🕵️"])
    ];

    private readonly IReadOnlyList<Guid> _players;
    private readonly IReadOnlyDictionary<Guid, string> _names;
    private readonly Random _rng;
    private readonly HashSet<Guid> _activePlayers;
    private readonly Dictionary<Guid, decimal> _scores = [];
    private readonly List<string> _highlights = [];

    private int _subRound = 1;
    private const int TotalSubRounds = 2;
    private string _phase = "ACTIVE"; // ACTIVE -> BOOM -> COMPLETED
    private Guid _holderId;
    private Guid? _lastSenderId;
    private int _fuseRemaining;
    private int _maxFuse;
    private int _passCount;
    private int _totalPassesAcrossMatch;
    private int _promptIdx;

    public HotPotatoGame(IReadOnlyList<Guid> players, IReadOnlyDictionary<Guid, string> names, int seed)
    {
        _players = players;
        _names = names;
        _rng = new Random(seed);
        _activePlayers = [.. players];
        foreach (var p in players) _scores[p] = 20m;
        StartNewBomb();
    }

    private void StartNewBomb()
    {
        var eligible = _players.Where(_activePlayers.Contains).ToList();
        if (eligible.Count == 0) eligible = _players.ToList();
        _holderId = eligible[_rng.Next(eligible.Count)];
        _lastSenderId = null;
        _maxFuse = _rng.Next(Math.Max(4, _players.Count), Math.Max(6, _players.Count + 4));
        _fuseRemaining = _maxFuse;
        _passCount = 0;
        _promptIdx = _rng.Next(QuickPrompts.Length);
        _phase = "ACTIVE";
        AddHighlight($"💣 بمب {_subRound} روشن شد و دست {_names[_holderId]} افتاد!");
    }

    private void AddHighlight(string text)
    {
        _highlights.Insert(0, text);
        if (_highlights.Count > 8) _highlights.RemoveAt(_highlights.Count - 1);
    }

    public (int? Seconds, string? Label) GetCurrentPhaseTimer() => _phase switch
    {
        "ACTIVE" => (12, $"بمب دست {_names[_holderId]}! سریع پاس بده"),
        "BOOM" => (8, "انفجار بمب!"),
        _ => (null, null)
    };

    public void SubmitAction(ArcadeActionInput input)
    {
        if (_phase != "ACTIVE")
            throw new DomainException("الان بمب در حال حرکت نیست.");
        if (input.PlayerId != _holderId)
            throw new DomainException("الان بمب دست تو نیست!");
        if (!input.TargetPlayerId.HasValue || input.TargetPlayerId.Value == input.PlayerId || !_scores.ContainsKey(input.TargetPlayerId.Value))
            throw new DomainException("باید یک بازیکن دیگر را برای پاس دادن بمب انتخاب کنی.");

        var targetId = input.TargetPlayerId.Value;
        if (_activePlayers.Count > 0 && !_activePlayers.Contains(targetId))
            throw new DomainException("نمی‌توانی بمب را به بازیکن قطع‌شده پاس بدهی!");
        var activeCount = _activePlayers.Count > 0 ? _activePlayers.Count : _players.Count;
        if (activeCount > 2 && _lastSenderId.HasValue && targetId == _lastSenderId.Value)
            throw new DomainException("نمی‌توانی بمب را فوراً به همان نفری که پاس داد برگردانی!");

        var prevHolder = _holderId;
        _scores[prevHolder] += 15m;
        _passCount++;
        _totalPassesAcrossMatch++;
        _fuseRemaining--;

        AddHighlight($"🔥 {_names[prevHolder]} بمب را پرت کرد سمت {_names[targetId]}! (+15)");

        _lastSenderId = prevHolder;
        _holderId = targetId;
        _promptIdx = (_promptIdx + 1) % QuickPrompts.Length;

        if (_fuseRemaining <= 0)
        {
            ExplodeCurrentHolder("فیتیله بمب تمام شد!");
        }
    }

    private void ExplodeCurrentHolder(string reason)
    {
        _scores[_holderId] = Math.Max(0m, _scores[_holderId] - 25m);
        foreach (var pid in _players.Where(id => id != _holderId))
            _scores[pid] += 35m;

        AddHighlight($"💥 بوووم! {reason} بمب توی دست {_names[_holderId]} منفجر شد! بقیه +35 امتیاز گرفتند.");
        _phase = "BOOM";
    }

    public void AdvanceByHost()
    {
        if (_phase == "ACTIVE")
        {
            ExplodeCurrentHolder("زمان پاس دادن تمام شد!");
            return;
        }
        if (_phase == "BOOM")
        {
            if (_subRound < TotalSubRounds)
            {
                _subRound++;
                StartNewBomb();
            }
            else
            {
                _phase = "COMPLETED";
            }
        }
    }

    public void ForceTimeoutAdvance() => AdvanceByHost();

    public void SetActivePlayers(IReadOnlyCollection<Guid> activePlayerIds)
    {
        // بمب هنگام قطع اتصال به بازیکن دیگری منتقل نمی‌شود؛ دست دارنده فعلی می‌ماند تا تایمر تمام شود
        _activePlayers.Clear();
        foreach (var id in activePlayerIds.Where(_scores.ContainsKey)) _activePlayers.Add(id);
    }

    public ArcadePublicSnapshot GetPublicSnapshot()
    {
        // Heat meter is independent of secret _maxFuse so exact fuse length is never leaked (#13)
        var dangerPct = _phase == "BOOM" ? 100 : Math.Min(92, 12 + _passCount * 14);
        return new(
            Kind,
            "💣 بمب ساعتی (Hot Potato)",
            "هر پاس +۱۵ امتیاز دارد؛ اما هرکس بمب دستش منفجر شود می‌سوزد!",
            _phase == "ACTIVE" ? $"ACTIVE_PASS_{_passCount}" : _phase,
            _phase == "ACTIVE" ? $"💣 بمب دست {_names[_holderId]}!" : _phase == "BOOM" ? "💥 انفجار!" : "پایان مینی‌گیم",
            _subRound,
            TotalSubRounds,
            IsCompleted,
            !IsCompleted,
            _phase == "ACTIVE" ? "منفجر کردن بمب 💥" : (_subRound < TotalSubRounds ? "بمب بعدی 💣" : "پایان بازی و محاسبه امتیاز 🏆"),
            _phase == "ACTIVE" ? QuickPrompts[_promptIdx].Question : $"💥 بمب دست {_names[_holderId]} ترکید!",
            _phase == "ACTIVE" ? $"تعداد پاس‌های موفق تا الان: {_passCount}" : "بازماندگان +۳۵ امتیاز گرفتند!",
            dangerPct,
            100,
            "حرارت و فشار بمب (فیتیله مخفی است!)",
            _phase == "ACTIVE" ? [_holderId] : [],
            [],
            [],
            [],
            [],
            _highlights.ToList(),
            new Dictionary<Guid, decimal>(_scores));
    }

    public ArcadePrivateSnapshot GetPrivateSnapshot(Guid playerId)
    {
        var isHolder = _phase == "ACTIVE" && playerId == _holderId;
        var p = QuickPrompts[_promptIdx];
        return new(
            playerId,
            isHolder ? "💣 بمب الان دست توئه!" : "🛡️ فعلاً در امانی",
            isHolder ? "سریع یکی رو انتخاب کن و بمب رو پاس بده!" : $"مراقب باش {_names[_holderId]} بمب رو سمت تو نندازه!",
            "هر پاس موفق +۱۵ امتیاز داره؛ ولی نمی‌دونی چند پاس دیگه فیتیله تموم می‌شه!",
            isHolder,
            "بازیکن هدف برای پرتاب بمب:",
            "TARGET_AND_CHOICE",
            null,
            null,
            null,
            p.Options.Select(o => new ArcadeChoiceOption(o, o, null, "danger")).ToList(),
            _players.Where(id => id != playerId && (_activePlayers.Count == 0 || _activePlayers.Contains(id)) && ((_activePlayers.Count > 0 ? _activePlayers.Count : _players.Count) <= 2 || id != _lastSenderId)).ToList(),
            null);
    }

    public IReadOnlyDictionary<Guid, decimal?> GetFinalRawScores() =>
        _totalPassesAcrossMatch == 0
            ? _players.ToDictionary(id => id, _ => (decimal?)null)
            : _players.ToDictionary(id => id, id => (decimal?)_scores[id]);
}

// =========================================================================
// 6. Blind Auction (حراج آشوب)
// =========================================================================
public sealed class BlindAuctionGame : IPartyArcadeGame
{
    public ArcadeGameKind Kind => ArcadeGameKind.BlindAuction;
    public bool IsCompleted => _phase == "COMPLETED";

    private sealed record MysteryCrate(string Name, string Hint, decimal RealValue, string RevealText);

    private static readonly MysteryCrate[] CratePool =
    [
        new("صندوق الماس سلطنتی 💎", "بسیار سنگین و از درزش نور طلایی می‌زنه بیرون!", 125m, "پر از الماس بود! (+125 امتیاز)"),
        new("چمدان مرموز بانکی 💼", "صدای سکه میاد... شاید هم پر از سنگ باشه!", 85m, "پر از اسکناس و سکه بود! (+85 امتیاز)"),
        new("جعبه عتیقه خاکی 🏺", "ظاهرش داغونه ولی بوی گنج می‌ده!", 105m, "یک گنج عتیقه گران‌قیمت بود! (+105 امتیاز)"),
        new("بسته شوخی دلقک 🤡", "توش یه چیزی تیک‌تاک می‌کنه... ریسک می‌کنی؟", -15m, "تله انفجاری بود! (-15 امتیاز)"),
        new("کیسه شانسی آشوب 🎒", "سبک و مشکوک؛ یا پوچه یا طلای خالص!", 65m, "یه مشت سکه نقره توش بود! (+65 امتیاز)"),
        new("تاج مخفی پادشاه 👑", "درخشش عجیبی داره و همه دنبالشن!", 140m, "تاج طلایی واقعی بود! (+140 امتیاز)")
    ];

    private readonly IReadOnlyList<Guid> _players;
    private readonly IReadOnlyDictionary<Guid, string> _names;
    private readonly HashSet<Guid> _activePlayers;
    private readonly HashSet<Guid> _participatedPlayers = [];
    private readonly List<MysteryCrate> _crates;
    private readonly Dictionary<Guid, int> _chips = [];
    private readonly Dictionary<Guid, decimal> _lootPoints = [];
    private readonly Dictionary<Guid, int> _currentBids = [];
    private readonly List<string> _highlights = [];

    private int _subRound = 1;
    private const int TotalSubRounds = 3;
    private string _phase = "BID"; // BID -> REVEAL -> COMPLETED

    public BlindAuctionGame(IReadOnlyList<Guid> players, IReadOnlyDictionary<Guid, string> names, int seed)
    {
        _players = players;
        _names = names;
        _activePlayers = [.. players];
        var rng = new Random(seed);
        _crates = CratePool.OrderBy(_ => rng.Next()).Take(TotalSubRounds).ToList();
        foreach (var p in players)
        {
            _chips[p] = 100;
            _lootPoints[p] = 0m;
        }
    }

    private MysteryCrate CurrentCrate => _crates[_subRound - 1];

    public (int? Seconds, string? Label) GetCurrentPhaseTimer() => _phase switch
    {
        "BID" => (25, "ثبت پیشنهاد مخفی حراج"),
        "REVEAL" => (9, "باز کردن صندوق حراج"),
        _ => (null, null)
    };

    public void SubmitAction(ArcadeActionInput input)
    {
        if (_phase != "BID")
            throw new DomainException("الان زمان پیشنهاد قیمت نیست.");
        if (!_chips.TryGetValue(input.PlayerId, out var budget))
            throw new DomainException("بازیکن یافت نشد.");
        if (!input.Amount.HasValue)
            throw new DomainException("مبلغ پیشنهاد ارسال نشده است.");

        var bid = input.Amount.Value;
        if (bid < 0 || bid > budget)
            throw new DomainException($"مبلغ پیشنهاد باید بین ۰ تا {budget} ژتون باشد.");

        _currentBids[input.PlayerId] = bid;
        _participatedPlayers.Add(input.PlayerId);

        if (_activePlayers.Count > 0 && _activePlayers.All(_currentBids.ContainsKey))
            ResolveAuction();
    }

    public void SetActivePlayers(IReadOnlyCollection<Guid> activePlayerIds)
    {
        _activePlayers.Clear();
        foreach (var id in activePlayerIds.Where(_chips.ContainsKey)) _activePlayers.Add(id);
        if (_phase == "BID" && _activePlayers.Count > 0 && _activePlayers.All(_currentBids.ContainsKey))
            ResolveAuction();
    }

    private void ResolveAuction()
    {
        _highlights.Clear();
        var crate = CurrentCrate;
        var maxBid = _currentBids.Values.DefaultIfEmpty(0).Max();

        if (maxBid <= 0)
        {
            _highlights.Add($"😴 هیچ‌کس روی «{crate.Name}» پیشنهاد نداد! محتواش: {crate.RevealText}");
        }
        else
        {
            var winners = _currentBids.Where(kv => kv.Value == maxBid).Select(kv => kv.Key).ToList();
            foreach (var w in winners)
            {
                _chips[w] -= maxBid;
                var gain = Math.Round(crate.RealValue / winners.Count, 1);
                _lootPoints[w] += gain;
            }
            var winnerNames = string.Join(" و ", winners.Select(id => _names[id]));
            _highlights.Add($"🔨 فروخته شد به {winnerNames} با قیمت {maxBid} ژتون!");
            _highlights.Add($"📦 محتوای صندوق: {crate.RevealText}");
        }

        _phase = "REVEAL";
    }

    public void AdvanceByHost()
    {
        if (_phase == "BID")
        {
            ResolveAuction();
            return;
        }
        if (_phase == "REVEAL")
        {
            if (_subRound < TotalSubRounds)
            {
                _subRound++;
                _currentBids.Clear();
                _phase = "BID";
            }
            else
            {
                _phase = "COMPLETED";
            }
        }
    }

    public void ForceTimeoutAdvance() => AdvanceByHost();

    private Dictionary<Guid, decimal> ComputeDisplayScores() =>
        _players.ToDictionary(id => id, id => Math.Max(0m, Math.Round(_lootPoints[id] + _chips[id] * 0.2m, 1)));

    public ArcadePublicSnapshot GetPublicSnapshot() => new(
        Kind,
        "🔨 حراج آشوب (Blind Auction)",
        "۱۰۰ ژتون داری! روی صندوق‌های مرموز پیشنهاد مخفی بده (ژتون باقی‌مانده × ۰.۲ امتیاز می‌ماند).",
        _phase,
        _phase == "BID" ? $"حراج صندوق {_subRound} از {TotalSubRounds}" : _phase == "REVEAL" ? "نتیجه چکش حراج" : "پایان حراج",
        _subRound,
        TotalSubRounds,
        IsCompleted,
        !IsCompleted,
        _phase == "BID" ? "زدن چکش حراج 🔨" : (_subRound < TotalSubRounds ? "صندوق بعدی 📦" : "پایان حراج و ثبت امتیاز 🏆"),
        CurrentCrate.Name,
        $"سرنخ صندوق: {CurrentCrate.Hint}",
        _currentBids.Count,
        _players.Count,
        "پیشنهادهای ثبت‌شده",
        _players,
        _currentBids.Keys.ToList(),
        [],
        [],
        _players.Select(id => new ArcadePublicItem(id.ToString(), _names[id], $"ژتون باقی‌مانده: {_chips[id]}", $"{ComputeDisplayScores()[id]} pts")).ToList(),
        _highlights.ToList(),
        ComputeDisplayScores());

    public ArcadePrivateSnapshot GetPrivateSnapshot(Guid playerId)
    {
        var budget = _chips.GetValueOrDefault(playerId, 0);
        var current = _currentBids.TryGetValue(playerId, out var b) ? $"پیشنهاد ثبت‌شده: {b} ژتون" : null;
        return new(
            playerId,
            $"💰 موجودی ژتون تو: {budget}",
            CurrentCrate.Name,
            "اگر برنده حراج شوی ژتونت کم می‌شود ولی امتیاز واقعی صندوق را می‌بری!",
            _phase == "BID",
            $"مبلغ پیشنهاد مخفی (۰ تا {budget} ژتون):",
            "BID",
            0,
            budget,
            budget,
            [],
            [],
            current);
    }

    public IReadOnlyDictionary<Guid, decimal?> GetFinalRawScores()
    {
        var display = ComputeDisplayScores();
        return _players.ToDictionary(id => id, id => _participatedPlayers.Contains(id) ? (decimal?)display[id] : null);
    }
}

// =========================================================================
// 7. Sheriff & Smuggler (قاچاقچی و کلانتر)
// =========================================================================
public sealed class SheriffAndSmugglerGame : IPartyArcadeGame
{
    public ArcadeGameKind Kind => ArcadeGameKind.SheriffAndSmuggler;
    public bool IsCompleted => _phase == "COMPLETED";

    private readonly IReadOnlyList<Guid> _players;
    private readonly IReadOnlyDictionary<Guid, string> _names;
    private readonly HashSet<Guid> _activePlayers;
    private readonly HashSet<Guid> _participatedPlayers = [];
    private readonly List<Guid> _sheriffOrder;
    private readonly Dictionary<Guid, decimal> _scores = [];
    private readonly Dictionary<Guid, string> _bags = []; // HONEST or CONTRABAND
    private readonly HashSet<Guid> _inspectedIds = [];
    private readonly List<string> _highlights = [];

    private int _subRound = 1;
    private const int TotalSubRounds = 2;
    private string _phase = "PACK"; // PACK -> INSPECT -> REVEAL -> COMPLETED

    public SheriffAndSmugglerGame(IReadOnlyList<Guid> players, IReadOnlyDictionary<Guid, string> names, int seed)
    {
        _players = players;
        _names = names;
        _activePlayers = [.. players];
        var rng = new Random(seed);
        _sheriffOrder = players.OrderBy(_ => rng.Next()).Take(TotalSubRounds).ToList();
        foreach (var p in players) _scores[p] = 0m;
    }

    private Guid CurrentSheriffId => _sheriffOrder[Math.Min(_subRound - 1, _sheriffOrder.Count - 1)];
    private List<Guid> CurrentMerchants => _players.Where(id => id != CurrentSheriffId).ToList();

    public (int? Seconds, string? Label) GetCurrentPhaseTimer() => _phase switch
    {
        "PACK" => (25, "بستن چمدان‌ها (سالم یا قاچاق)"),
        "INSPECT" => (25, $"بازرسی کلانتر ({_names[CurrentSheriffId]})"),
        "REVEAL" => (10, "باز شدن چمدان‌ها"),
        _ => (null, null)
    };

    public void SubmitAction(ArcadeActionInput input)
    {
        if (!_scores.ContainsKey(input.PlayerId))
            throw new DomainException("بازیکن در این بازی نیست.");
        if (_phase == "PACK")
        {
            if (input.PlayerId == CurrentSheriffId)
                throw new DomainException("کلانتر چمدان نمی‌بندد؛ منتظر بازرسی بمان!");
            if (input.Choice is not ("HONEST" or "CONTRABAND"))
                throw new DomainException("انتخاب نامعتبر است.");

            _bags[input.PlayerId] = input.Choice;
            _participatedPlayers.Add(input.PlayerId);
            var activeMerchants = CurrentMerchants.Where(_activePlayers.Contains).ToList();
            if (activeMerchants.Count > 0 && activeMerchants.All(_bags.ContainsKey))
            {
                _phase = "INSPECT";
                if (_activePlayers.Count > 0 && !_activePlayers.Contains(CurrentSheriffId))
                    ResolveTurn();
            }
            return;
        }

        if (_phase == "INSPECT")
        {
            if (input.PlayerId != CurrentSheriffId)
                throw new DomainException("فقط کلانتر این دور می‌تواند بازرسی کند!");

            _participatedPlayers.Add(input.PlayerId);

            if (input.Choice == "FINISH_INSPECT")
            {
                ResolveTurn();
                return;
            }

            if (!input.TargetPlayerId.HasValue ||
                input.TargetPlayerId.Value == CurrentSheriffId ||
                !_scores.ContainsKey(input.TargetPlayerId.Value))
            {
                throw new DomainException("یک مسافر معتبر را برای تفتیش انتخاب کن.");
            }

            var t = input.TargetPlayerId.Value;
            if (!_inspectedIds.Add(t))
                _inspectedIds.Remove(t);

            if (_inspectedIds.Count >= 2)
                ResolveTurn();
        }
    }

    private void ResolveTurn()
    {
        _highlights.Clear();
        foreach (var m in CurrentMerchants)
        {
            var bag = _bags.GetValueOrDefault(m, "HONEST");
            var inspected = _inspectedIds.Contains(m);

            if (inspected)
            {
                if (bag == "CONTRABAND")
                {
                    _scores[CurrentSheriffId] += 55m;
                    _highlights.Add($"🚨 کلانتر مچ {_names[m]} را با بار قاچاق گرفت! (کلانتر +55)");
                }
                else
                {
                    _scores[m] += 70m;
                    _scores[CurrentSheriffId] = Math.Max(0m, _scores[CurrentSheriffId] - 10m);
                    _highlights.Add($"😇 چمدان {_names[m]} کاملاً قانونی بود! کلانتر خسارت داد ({_names[m]} +70)");
                }
            }
            else
            {
                var pts = bag == "CONTRABAND" ? 85m : 40m;
                _scores[m] += pts;
                _highlights.Add(bag == "CONTRABAND"
                    ? $"😎 {_names[m]} بار قاچاق رو از زیر چشم کلانتر رد کرد! (+85)"
                    : $"📦 {_names[m]} بار قانونی رو سالم رد کرد (+40).");
            }
        }
        _phase = "REVEAL";
    }

    public void AdvanceByHost()
    {
        if (_phase == "PACK") { _phase = "INSPECT"; return; }
        if (_phase == "INSPECT") { ResolveTurn(); return; }
        if (_phase == "REVEAL")
        {
            if (_subRound < TotalSubRounds)
            {
                _subRound++;
                _bags.Clear();
                _inspectedIds.Clear();
                _phase = "PACK";
            }
            else
            {
                _phase = "COMPLETED";
            }
        }
    }

    public void ForceTimeoutAdvance() => AdvanceByHost();

    public void SetActivePlayers(IReadOnlyCollection<Guid> activePlayerIds)
    {
        _activePlayers.Clear();
        foreach (var id in activePlayerIds.Where(_scores.ContainsKey)) _activePlayers.Add(id);
        if (_activePlayers.Count == 0) return;

        if (_phase == "PACK")
        {
            var activeMerchants = CurrentMerchants.Where(_activePlayers.Contains).ToList();
            if (activeMerchants.Count > 0 && activeMerchants.All(_bags.ContainsKey))
            {
                _phase = "INSPECT";
                if (!_activePlayers.Contains(CurrentSheriffId))
                    ResolveTurn();
            }
        }
        else if (_phase == "INSPECT" && !_activePlayers.Contains(CurrentSheriffId))
        {
            ResolveTurn();
        }
    }

    public ArcadePublicSnapshot GetPublicSnapshot() => new(
        Kind,
        "🤠 کلانتر و قاچاقچی (Sheriff)",
        "چمدان قانونی (+۴۰) یا قاچاق (+۸۵) ببند؛ کلانتر می‌تواند تا ۲ نفر را تفتیش کند!",
        _phase,
        _phase == "PACK" ? "بستن مخفی چمدان‌ها" : _phase == "INSPECT" ? $"بازجویی کلانتر {_names[CurrentSheriffId]}" : _phase == "REVEAL" ? "نتیجه بازرسی" : "پایان مینی‌گیم",
        _subRound,
        TotalSubRounds,
        IsCompleted,
        !IsCompleted,
        _phase == "PACK" ? "شروع بازرسی کلانتر 🤠" : _phase == "INSPECT" ? "اعلام نتیجه تفتیش 🚨" : (_subRound < TotalSubRounds ? "کلانتر بعدی ⏭" : "پایان بازی 🏆"),
        $"کلانتر این دور: 🤠 {_names[CurrentSheriffId]}",
        _phase == "PACK" ? "مسافران مخفیانه چمدانشان را می‌بندند..." : _phase == "INSPECT" ? "کلانتر! تا ۲ چمدان مشکوک را برای تفتیش انتخاب کن (یا رد شو)." : "نتیجه گمرک:",
        _phase == "PACK" ? _bags.Count : _inspectedIds.Count,
        _phase == "PACK" ? CurrentMerchants.Count : 2,
        _phase == "PACK" ? "چمدان‌های آماده" : "تعداد تفتیش کلانتر",
        _phase == "PACK" ? CurrentMerchants : _phase == "INSPECT" ? [CurrentSheriffId] : [],
        _phase == "PACK" ? _bags.Keys.ToList() : _inspectedIds.ToList(),
        [],
        [],
        [],
        _highlights.ToList(),
        new Dictionary<Guid, decimal>(_scores));

    public ArcadePrivateSnapshot GetPrivateSnapshot(Guid playerId)
    {
        var isSheriff = playerId == CurrentSheriffId;
        if (_phase == "PACK")
        {
            var cur = _bags.TryGetValue(playerId, out var b) ? (b == "CONTRABAND" ? "💎 بار قاچاق (+85)" : "📦 بار قانونی (+40)") : null;
            return new(
                playerId,
                isSheriff ? "🤠 تو کلانتر این دور هستی!" : "🧳 تو مسافر گمرک هستی",
                isSheriff ? "آماده بازجویی باش" : "توی چمدانت چی می‌ذاری؟",
                isSheriff ? "به رفتار مسافرها دقت کن تا قاچاقچی‌ها رو شکار کنی!" : "اگر کلانتر چمدان قانونیت رو بگرده +۷۰ خسارت می‌گیری!",
                !isSheriff,
                "محتوای چمدانت را انتخاب کن:",
                "CHOICE",
                null,
                null,
                null,
                [
                    new("HONEST", "📦 بار قانونی (+40 / خسارت +70)", "اگر تفتیش بشی کلانتر جریمه می‌شه!", "success"),
                    new("CONTRABAND", "💎 بار قاچاق (+85)", "سود عالی، ولی اگر لو بری ۰ می‌گیری!", "danger")
                ],
                [],
                cur);
        }

        if (_phase == "INSPECT")
        {
            return new(
                playerId,
                isSheriff ? "🤠 نوبت تفتیش توست!" : "🧳 جلوی گمرک ایستاده‌ای...",
                isSheriff ? $"تا ۲ نفر رو انتخاب کن ({_inspectedIds.Count}/2)" : "چهره بی‌گناه بگیر تا کلانتر شک نکنه!",
                "با انتخاب ۲ نفر یا زدن دکمه پایان، چمدان‌ها باز می‌شوند.",
                isSheriff,
                "مسافران مشکوک برای تفتیش:",
                "TARGET_MULTI_OR_PASS",
                null,
                null,
                null,
                [new("FINISH_INSPECT", "✅ پایان تفتیش و باز کردن چمدان‌ها", null, "success")],
                CurrentMerchants,
                _inspectedIds.Count > 0 ? $"انتخاب‌شده: {string.Join("، ", _inspectedIds.Select(id => _names[id]))}" : null);
        }

        return new(playerId, isSheriff ? "🤠 کلانتر" : "🧳 مسافر", null, null, false, null, null, null, null, null, [], [], null);
    }

    public IReadOnlyDictionary<Guid, decimal?> GetFinalRawScores() =>
        _players.ToDictionary(id => id, id => _participatedPlayers.Contains(id) ? (decimal?)_scores[id] : null);
}

// =========================================================================
// 8. Minority Rule (تله اکثریت)
// =========================================================================
public sealed class MinorityRuleGame : IPartyArcadeGame
{
    public ArcadeGameKind Kind => ArcadeGameKind.MinorityRule;
    public bool IsCompleted => _phase == "COMPLETED";

    private readonly IReadOnlyList<Guid> _players;
    private readonly IReadOnlyDictionary<Guid, string> _names;
    private readonly HashSet<Guid> _activePlayers;
    private readonly HashSet<Guid> _participatedPlayers = [];
    private readonly IReadOnlyList<(string Question, string OptionA, string OptionB)> _prompts;
    private readonly Dictionary<Guid, decimal> _scores = [];
    private readonly Dictionary<Guid, string> _votes = [];
    private readonly List<string> _highlights = [];

    private int _subRound = 1;
    private const int TotalSubRounds = 3;
    private string _phase = "VOTE"; // VOTE -> REVEAL -> COMPLETED

    public MinorityRuleGame(
        IReadOnlyList<Guid> players,
        IReadOnlyDictionary<Guid, string> names,
        IReadOnlyList<(string Question, string OptionA, string OptionB)> prompts)
    {
        if (prompts is null || prompts.Count == 0)
            throw new DomainException("Minority Rule requires at least one prompt.");

        _players = players;
        _names = names;
        _activePlayers = [.. players];
        _prompts = prompts;
        foreach (var p in players) _scores[p] = 0m;
    }

    private (string Question, string OptionA, string OptionB) Current => _prompts[(_subRound - 1) % _prompts.Count];

    public (int? Seconds, string? Label) GetCurrentPhaseTimer() => _phase switch
    {
        "VOTE" => (22, "رأی‌گیری تله اکثریت"),
        "REVEAL" => (8, "اعلام گروه اقلیت برنده"),
        _ => (null, null)
    };

    public void SubmitAction(ArcadeActionInput input)
    {
        if (!_scores.ContainsKey(input.PlayerId))
            throw new DomainException("بازیکن در این بازی نیست.");
        if (_phase != "VOTE")
            throw new DomainException("الان زمان رأی‌گیری نیست.");
        if (input.Choice is not ("A" or "B"))
            throw new DomainException("گزینه نامعتبر است.");

        _votes[input.PlayerId] = input.Choice;
        _participatedPlayers.Add(input.PlayerId);
        if (_activePlayers.Count > 0 && _activePlayers.All(_votes.ContainsKey))
            ResolveQuestion();
    }

    public void SetActivePlayers(IReadOnlyCollection<Guid> activePlayerIds)
    {
        _activePlayers.Clear();
        foreach (var id in activePlayerIds.Where(_scores.ContainsKey)) _activePlayers.Add(id);
        if (_phase == "VOTE" && _activePlayers.Count > 0 && _activePlayers.All(_votes.ContainsKey))
            ResolveQuestion();
    }

    private void ResolveQuestion()
    {
        _highlights.Clear();
        var groupA = _votes.Where(kv => kv.Value == "A").Select(kv => kv.Key).ToList();
        var groupB = _votes.Where(kv => kv.Value == "B").Select(kv => kv.Key).ToList();

        _highlights.Add($"🔵 {Current.OptionA}: {groupA.Count} رأی | 🔴 {Current.OptionB}: {groupB.Count} رأی");

        if (_votes.Count == 0)
        {
            _highlights.Add("⏱ هیچ رأیی ثبت نشد؛ امتیازی در این سؤال داده نشد.");
        }
        else if (groupA.Count == groupB.Count || groupA.Count == 0 || groupB.Count == 0)
        {
            foreach (var id in _votes.Keys) _scores[id] += 15m;
            _highlights.Add("⚖️ مساوی یا اجماع کامل! همه رأی‌دهندگان فقط +۱۵ امتیاز گرفتند.");
        }
        else
        {
            var winners = groupA.Count < groupB.Count ? groupA : groupB;
            var winLabel = groupA.Count < groupB.Count ? Current.OptionA : Current.OptionB;
            foreach (var w in winners) _scores[w] += 60m;
            _highlights.Add($"🏆 اقلیت هوشمند («{winLabel}») برنده شد! +۶۰ امتیاز برای: {string.Join("، ", winners.Select(id => _names[id]))}");
        }

        _phase = "REVEAL";
    }

    public void AdvanceByHost()
    {
        if (_phase == "VOTE") { ResolveQuestion(); return; }
        if (_phase == "REVEAL")
        {
            if (_subRound < TotalSubRounds)
            {
                _subRound++;
                _votes.Clear();
                _phase = "VOTE";
            }
            else
            {
                _phase = "COMPLETED";
            }
        }
    }

    public void ForceTimeoutAdvance() => AdvanceByHost();

    public ArcadePublicSnapshot GetPublicSnapshot() => new(
        Kind,
        "⚖️ تله اکثریت (Minority Rule)",
        "فقط گروهی که تعداد رأیش کمتر باشد (+۶۰ امتیاز) برنده است! بقیه رو گول بزن!",
        _phase,
        _phase == "VOTE" ? $"دوراهی {_subRound} از {TotalSubRounds}" : _phase == "REVEAL" ? "نتیجه اقلیت" : "پایان مینی‌گیم",
        _subRound,
        TotalSubRounds,
        IsCompleted,
        !IsCompleted,
        _phase == "VOTE" ? "بستن آرا و افشای اقلیت ⚖️" : (_subRound < TotalSubRounds ? "سؤال بعدی ⏭" : "پایان بازی 🏆"),
        Current.Question,
        "برخلاف همیشه، اگر اکثریت باشی می‌بازی! دست بقیه رو بخون!",
        _votes.Count,
        _players.Count,
        "رأی‌های ثبت‌شده",
        _players,
        _votes.Keys.ToList(),
        [new("A", Current.OptionA), new("B", Current.OptionB)],
        [],
        [],
        _highlights.ToList(),
        new Dictionary<Guid, decimal>(_scores));

    public ArcadePrivateSnapshot GetPrivateSnapshot(Guid playerId)
    {
        var cur = _votes.TryGetValue(playerId, out var c)
            ? (c == "A" ? Current.OptionA : Current.OptionB)
            : null;
        return new(
            playerId,
            "🧠 ذهن‌خوانی جمع",
            "کدوم گزینه رأی کمتری میاره؟",
            "با کل‌کل بقیه رو بفرست سمت یه گزینه و خودت مخفیانه اون یکی رو بزن!",
            _phase == "VOTE",
            "انتخاب مخفی تو:",
            "CHOICE",
            null,
            null,
            null,
            [
                new("A", $"🔵 {Current.OptionA}", null, "primary"),
                new("B", $"🔴 {Current.OptionB}", null, "danger")
            ],
            [],
            cur);
    }

    public IReadOnlyDictionary<Guid, decimal?> GetFinalRawScores() =>
        _players.ToDictionary(id => id, id => _participatedPlayers.Contains(id) ? (decimal?)_scores[id] : null);
}

// =========================================================================
// 9. Chaos Court (دادگاه پارتی)
// =========================================================================
public sealed class ChaosCourtGame : IPartyArcadeGame
{
    public ArcadeGameKind Kind => ArcadeGameKind.ChaosCourt;
    public bool IsCompleted => _phase == "COMPLETED";

    private readonly IReadOnlyList<Guid> _players;
    private readonly IReadOnlyDictionary<Guid, string> _names;
    private readonly HashSet<Guid> _activePlayers;
    private readonly HashSet<Guid> _participatedPlayers = [];
    private readonly IReadOnlyList<string> _cases;
    private readonly Random _rng;
    private readonly Dictionary<Guid, decimal> _scores = [];
    private readonly Dictionary<Guid, string> _defenses = [];
    private readonly Dictionary<Guid, Guid> _juryVotes = [];
    private readonly List<string> _highlights = [];

    private int _subRound = 1;
    private const int TotalSubRounds = 2;
    private string _phase = "DEFENSE"; // DEFENSE -> JURY_VOTE -> VERDICT -> COMPLETED
    private readonly HashSet<Guid> _previousDefendants = [];
    private Guid _defendantA;
    private Guid _defendantB;

    public ChaosCourtGame(IReadOnlyList<Guid> players, IReadOnlyDictionary<Guid, string> names, IReadOnlyList<string> cases, int seed)
    {
        if (cases is null || cases.Count == 0)
            throw new DomainException("Chaos Court requires at least one case.");

        _players = players;
        _names = names;
        _activePlayers = [.. players];
        _cases = cases;
        _rng = new Random(seed);
        foreach (var p in players) _scores[p] = 0m;
        PickDefendants();
    }

    private void PickDefendants()
    {
        _defenses.Clear();
        _juryVotes.Clear();
        var fresh = _players.Where(id => !_previousDefendants.Contains(id)).OrderBy(_ => _rng.Next()).ToList();
        var fallback = _players.Where(id => _previousDefendants.Contains(id)).OrderBy(_ => _rng.Next()).ToList();
        var pair = fresh.Concat(fallback).Take(2).ToList();
        _defendantA = pair[0];
        _defendantB = pair[1];
        _previousDefendants.Add(_defendantA);
        _previousDefendants.Add(_defendantB);
    }

    private List<Guid> JuryMembers => _players.Where(id => id != _defendantA && id != _defendantB).ToList();
    private string CurrentCase => _cases[(_subRound - 1) % _cases.Count];

    public (int? Seconds, string? Label) GetCurrentPhaseTimer() => _phase switch
    {
        "DEFENSE" => (30, "نوشتن دفاعیه دو متهم"),
        "JURY_VOTE" => (25, "رأی‌گیری هیئت‌منصفه"),
        "VERDICT" => (10, "حکم نهایی دادگاه"),
        _ => (null, null)
    };

    public void SubmitAction(ArcadeActionInput input)
    {
        if (!_scores.ContainsKey(input.PlayerId))
            throw new DomainException("بازیکن در این بازی نیست.");
        if (_phase == "DEFENSE")
        {
            if (input.PlayerId != _defendantA && input.PlayerId != _defendantB)
                throw new DomainException("فقط دو متهم این پرونده دفاعیه می‌نویسند!");
            var text = (input.Text ?? "").Trim();
            if (text.Length < 2)
                throw new DomainException("یک دفاعیه کوتاه (حداقل ۲ حرف) بنویس!");

            _defenses[input.PlayerId] = text.Length > 140 ? text[..140] : text;
            _participatedPlayers.Add(input.PlayerId);
            var activeDefs = new[] { _defendantA, _defendantB }.Where(_activePlayers.Contains).ToList();
            if (activeDefs.Count > 0 && activeDefs.All(_defenses.ContainsKey))
                _phase = "JURY_VOTE";
            return;
        }

        if (_phase == "JURY_VOTE")
        {
            if (input.PlayerId == _defendantA || input.PlayerId == _defendantB)
                throw new DomainException("متهم‌ها نمی‌توانند به خودشان رأی بدهند!");
            if (!input.TargetPlayerId.HasValue || (input.TargetPlayerId.Value != _defendantA && input.TargetPlayerId.Value != _defendantB))
                throw new DomainException("باید یکی از دو متهم را به‌عنوان بی‌گناه/قانع‌کننده‌تر انتخاب کنی.");

            _juryVotes[input.PlayerId] = input.TargetPlayerId.Value;
            _participatedPlayers.Add(input.PlayerId);
            var activeJury = JuryMembers.Where(_activePlayers.Contains).ToList();
            if (activeJury.Count > 0 && activeJury.All(_juryVotes.ContainsKey))
                ResolveVerdict();
        }
    }

    public void SetActivePlayers(IReadOnlyCollection<Guid> activePlayerIds)
    {
        _activePlayers.Clear();
        foreach (var id in activePlayerIds.Where(_scores.ContainsKey)) _activePlayers.Add(id);
        if (_activePlayers.Count == 0) return;

        if (_phase == "DEFENSE")
        {
            var activeDefs = new[] { _defendantA, _defendantB }.Where(_activePlayers.Contains).ToList();
            if (activeDefs.Count == 0 || activeDefs.All(_defenses.ContainsKey))
            {
                _phase = "JURY_VOTE";
                var activeJuryAfter = JuryMembers.Where(_activePlayers.Contains).ToList();
                if (activeJuryAfter.Count == 0)
                    ResolveVerdict();
            }
        }
        else if (_phase == "JURY_VOTE")
        {
            var activeJury = JuryMembers.Where(_activePlayers.Contains).ToList();
            if (activeJury.Count == 0 || activeJury.All(_juryVotes.ContainsKey))
                ResolveVerdict();
        }
    }

    private void ResolveVerdict()
    {
        _highlights.Clear();
        if (_juryVotes.Count == 0)
        {
            _highlights.Add("⏱ هیئت‌منصفه رأیی ثبت نکرد؛ پرونده بدون امتیاز بسته شد.");
            _phase = "VERDICT";
            return;
        }

        var votesA = _juryVotes.Values.Count(v => v == _defendantA);
        var votesB = _juryVotes.Values.Count(v => v == _defendantB);

        if (votesA == votesB)
        {
            _scores[_defendantA] += 40m;
            _scores[_defendantB] += 40m;
            foreach (var j in _juryVotes.Keys) _scores[j] += 25m;
            _highlights.Add($"⚖️ دادگاه مساوی شد ({votesA} به {votesB})! هر دو متهم +۴۰ و هیئت‌منصفه +۲۵ گرفتند.");
        }
        else
        {
            var winner = votesA > votesB ? _defendantA : _defendantB;
            var loser = winner == _defendantA ? _defendantB : _defendantA;
            _scores[winner] += 80m;
            _scores[loser] += 10m;
            foreach (var (voter, pick) in _juryVotes)
            {
                if (pick == winner) _scores[voter] += 40m;
            }
            _highlights.Add($"👨‍⚖️ حکم دادگاه: {_names[winner]} تبرئه شد (+80) و {_names[loser]} گناهکار شناخته شد!");
        }

        _phase = "VERDICT";
    }

    public void AdvanceByHost()
    {
        if (_phase == "DEFENSE") { _phase = "JURY_VOTE"; return; }
        if (_phase == "JURY_VOTE") { ResolveVerdict(); return; }
        if (_phase == "VERDICT")
        {
            if (_subRound < TotalSubRounds)
            {
                _subRound++;
                PickDefendants();
                _phase = "DEFENSE";
            }
            else
            {
                _phase = "COMPLETED";
            }
        }
    }

    public void ForceTimeoutAdvance() => AdvanceByHost();

    public ArcadePublicSnapshot GetPublicSnapshot()
    {
        var items = new List<ArcadePublicItem>();
        if (_phase != "DEFENSE")
        {
            items.Add(new(_defendantA.ToString(), $"متهم ۱: {_names[_defendantA]}", _defenses.GetValueOrDefault(_defendantA, "سکوت کرد!"), "دفاعیه ۱"));
            items.Add(new(_defendantB.ToString(), $"متهم ۲: {_names[_defendantB]}", _defenses.GetValueOrDefault(_defendantB, "سکوت کرد!"), "دفاعیه ۲"));
        }

        return new(
            Kind,
            "👨‍⚖️ دادگاه پارتی (Chaos Court)",
            "دو متهم دفاعیه خنده‌دار می‌نویسند و هیئت‌منصفه تصمیم می‌گیرد چه کسی تبرئه شود!",
            _phase,
            _phase == "DEFENSE" ? "ثبت دفاعیه متهم‌ها" : _phase == "JURY_VOTE" ? "رأی هیئت‌منصفه" : _phase == "VERDICT" ? "اعلام حکم" : "پایان دادگاه",
            _subRound,
            TotalSubRounds,
            IsCompleted,
            !IsCompleted,
            _phase == "DEFENSE" ? "شروع رأی‌گیری هیئت‌منصفه ⚖️" : _phase == "JURY_VOTE" ? "اعلام حکم قاضی 👨‍⚖️" : (_subRound < TotalSubRounds ? "پرونده بعدی 📜" : "پایان دادگاه 🏆"),
            $"📜 پرونده {_subRound}: {CurrentCase}",
            $"متهمان در جایگاه: {_names[_defendantA]} در برابر {_names[_defendantB]}",
            _phase == "DEFENSE" ? _defenses.Count : _juryVotes.Count,
            _phase == "DEFENSE" ? 2 : JuryMembers.Count,
            _phase == "DEFENSE" ? "دفاعیه‌های ثبت‌شده" : "آرای هیئت‌منصفه",
            _phase == "DEFENSE" ? [_defendantA, _defendantB] : _phase == "JURY_VOTE" ? JuryMembers : [],
            _phase == "DEFENSE" ? _defenses.Keys.ToList() : _juryVotes.Keys.ToList(),
            [],
            [new("جایگاه متهمان", [_defendantA, _defendantB])],
            items,
            _highlights.ToList(),
            new Dictionary<Guid, decimal>(_scores));
    }

    public ArcadePrivateSnapshot GetPrivateSnapshot(Guid playerId)
    {
        var isDefendant = playerId == _defendantA || playerId == _defendantB;
        if (_phase == "DEFENSE")
        {
            return new(
                playerId,
                isDefendant ? "⚖️ تو متهم هستی!" : "👨‍⚖️ تو عضو هیئت‌منصفه‌ای",
                isDefendant ? "بهترین و خنده‌دارترین دفاعیه رو بنویس!" : "منتظر دفاعیه دو متهم بمان...",
                CurrentCase,
                isDefendant && !_defenses.ContainsKey(playerId),
                "دفاعیه یک‌خطی خودت را بنویس:",
                "TEXT",
                null,
                null,
                null,
                [],
                [],
                _defenses.TryGetValue(playerId, out var d) ? $"دفاعیه ثبت‌شده: {d}" : null);
        }

        if (_phase == "JURY_VOTE")
        {
            return new(
                playerId,
                isDefendant ? "⚖️ منتظر حکم هیئت‌منصفه..." : "👨‍⚖️ نوبت رأی توست!",
                isDefendant ? "دفاعیه‌ات روی میز قاضیه!" : "دفاعیه کدوم متهم قانع‌کننده‌تر و باحال‌تر بود؟",
                "اگر با اکثریت هیئت‌منصفه هم‌رأی باشی +۴۰ امتیاز می‌گیری!",
                !isDefendant,
                "چه کسی تبرئه شود؟",
                "TARGET",
                null,
                null,
                null,
                [],
                [_defendantA, _defendantB],
                _juryVotes.TryGetValue(playerId, out var v) ? $"رأی تبرئه به: {_names[v]}" : null);
        }

        return new(playerId, isDefendant ? "⚖️ متهم" : "👨‍⚖️ هیئت‌منصفه", null, null, false, null, null, null, null, null, [], [], null);
    }

    public IReadOnlyDictionary<Guid, decimal?> GetFinalRawScores() =>
        _players.ToDictionary(id => id, id => _participatedPlayers.Contains(id) ? (decimal?)_scores[id] : null);
}