using ChaosParty.Domain.Exceptions;

namespace ChaosParty.Domain.MiniGames.Arcade;

// =========================================================================
// 10. Heist Crew (سرقت بانکی)
// =========================================================================
public sealed class HeistCrewGame : IPartyArcadeGame
{
    public ArcadeGameKind Kind => ArcadeGameKind.HeistCrew;
    public bool IsCompleted => _phase == "COMPLETED";

    private static readonly int[] StepLoot = [30, 55, 85, 120, 165];
    private static readonly int[] StepPoliceRiskPct = [15, 30, 50, 75, 95];

    private readonly IReadOnlyList<Guid> _players;
    private readonly IReadOnlyDictionary<Guid, string> _names;
    private readonly Random _rng;
    private readonly HashSet<Guid> _activePlayers;
    private readonly HashSet<Guid> _participatedPlayers = [];
    private readonly Dictionary<Guid, decimal> _scores = [];
    private readonly HashSet<Guid> _escapedThisRaid = [];
    private readonly HashSet<Guid> _forfeitedThisRaid = [];
    private readonly Dictionary<Guid, string> _stepChoices = [];
    private readonly List<string> _highlights = [];

    private int _subRound = 1;
    private const int TotalSubRounds = 2;
    private int _step = 0; // 0..4
    private string _phase = "DECIDE"; // DECIDE -> RAID_END -> COMPLETED

    public HeistCrewGame(IReadOnlyList<Guid> players, IReadOnlyDictionary<Guid, string> names, int seed)
    {
        _players = players;
        _names = names;
        _rng = new Random(seed);
        _activePlayers = [.. players];
        foreach (var p in players) _scores[p] = 0m;
    }

    private List<Guid> ActiveRobbers => _players
        .Where(id => !_escapedThisRaid.Contains(id) && !_forfeitedThisRaid.Contains(id) && (_activePlayers.Count == 0 || _activePlayers.Contains(id)))
        .ToList();

    private void AddHighlight(string text)
    {
        _highlights.Insert(0, text);
        if (_highlights.Count > 8) _highlights.RemoveAt(_highlights.Count - 1);
    }

    public (int? Seconds, string? Label) GetCurrentPhaseTimer() => _phase switch
    {
        "DECIDE" => (18, $"مرحله {_step + 1} گاوصندوق: بمونی یا فرار کنی؟"),
        "RAID_END" => (9, "نتیجه سرقت بانکی"),
        _ => (null, null)
    };

    public void SubmitAction(ArcadeActionInput input)
    {
        if (!_scores.ContainsKey(input.PlayerId))
            throw new DomainException("بازیکن در این بازی نیست.");
        if (_phase != "DECIDE")
            throw new DomainException("الان زمان تصمیم‌گیری نیست.");
        if (_escapedThisRaid.Contains(input.PlayerId))
            throw new DomainException("تو قبلاً با غنیمتت فرار کرده‌ای!");
        if (_forfeitedThisRaid.Contains(input.PlayerId))
            throw new DomainException("به‌دلیل قطع اتصال، در این سرقت حذف شده‌ای؛ در سرقت بعدی شرکت می‌کنی.");
        if (input.Choice is not ("STAY" or "ESCAPE"))
            throw new DomainException("انتخاب باید ماندن (STAY) یا فرار (ESCAPE) باشد.");

        _stepChoices[input.PlayerId] = input.Choice;
        _participatedPlayers.Add(input.PlayerId);
        var active = ActiveRobbers;
        if (active.Count > 0 && active.All(_stepChoices.ContainsKey))
            ResolveStep();
    }

    public void SetActivePlayers(IReadOnlyCollection<Guid> activePlayerIds)
    {
        _activePlayers.Clear();
        foreach (var id in activePlayerIds.Where(_scores.ContainsKey)) _activePlayers.Add(id);
        if (_activePlayers.Count == 0) return;

        if (_phase == "DECIDE")
        {
            // بازیکنانی که وسط سرقت قطع می‌شوند از سرقت جاری بدون غنیمت حذف می‌شوند تا نتوانند با قطع/وصل از پلیس فرار کنند
            foreach (var id in _players)
            {
                if (!_activePlayers.Contains(id) && !_escapedThisRaid.Contains(id) && _forfeitedThisRaid.Add(id))
                {
                    _stepChoices.Remove(id);
                    AddHighlight($"⚡ {_names[id]} قطع شد و بدون غنیمت از این سرقت خارج شد.");
                }
            }

            var active = ActiveRobbers;
            if (active.Count == 0 || active.All(_stepChoices.ContainsKey))
                ResolveStep();
        }
    }

    private void ResolveStep()
    {
        var currentLoot = StepLoot[_step];
        var riskPct = StepPoliceRiskPct[_step];
        var active = ActiveRobbers;

        var escapers = active.Where(id => _stepChoices.GetValueOrDefault(id, "ESCAPE") == "ESCAPE").ToList();
        var stayers = active.Where(id => _stepChoices.GetValueOrDefault(id, "ESCAPE") == "STAY").ToList();

        foreach (var e in escapers)
        {
            _escapedThisRaid.Add(e);
            _scores[e] += currentLoot;
        }

        if (escapers.Count > 0)
            AddHighlight($"🏃 {string.Join("، ", escapers.Select(id => _names[id]))} با +{currentLoot} غنیمت سالم فرار کردند!");

        if (stayers.Count == 0)
        {
            AddHighlight("✅ همه بازیکنان حاضر از بانک خارج شدند؛ سرقت این مرحله تمام شد!");
            _phase = "RAID_END";
            return;
        }

        var policeArrived = _rng.Next(100) < riskPct;
        if (policeArrived)
        {
            AddHighlight($"🚔 آژیر خطر! پلیس رسید و {string.Join("، ", stayers.Select(id => _names[id]))} دستگیر شدند (۰ غنیمت)!");
            _phase = "RAID_END";
            return;
        }

        if (_step >= StepLoot.Length - 1)
        {
            var jackpot = StepLoot[^1] + 25;
            foreach (var s in stayers)
            {
                _escapedThisRaid.Add(s);
                _scores[s] += jackpot;
            }
            AddHighlight($"💎 شاهکار! {string.Join("، ", stayers.Select(id => _names[id]))} کل گاوصندوق رو خالی کردند (+{jackpot})!");
            _phase = "RAID_END";
            return;
        }

        _step++;
        _stepChoices.Clear();
        AddHighlight($"🔓 طبقه {_step + 1} گاوصندوق باز شد! غنیمت رسید به {StepLoot[_step]} (خطر پلیس: {StepPoliceRiskPct[_step]}%)");
    }

    public void AdvanceByHost()
    {
        if (_phase == "DECIDE") { ResolveStep(); return; }
        if (_phase == "RAID_END")
        {
            if (_subRound < TotalSubRounds)
            {
                _subRound++;
                _step = 0;
                _escapedThisRaid.Clear();
                _forfeitedThisRaid.Clear();
                _stepChoices.Clear();
                _phase = "DECIDE";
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
        "🏦 سرقت بانکی (Heist Crew)",
        "هر لحظه غنیمت گاوصندوق بیشتر می‌شه، ولی خطر رسیدن پلیس هم بالا می‌ره! طمع می‌کنی یا فرار؟",
        _phase == "DECIDE" ? $"DECIDE_S{_step}" : _phase,
        _phase == "DECIDE" ? $"گاوصندوق سطح {_step + 1} از 5" : _phase == "RAID_END" ? "پایان سرقت" : "پایان مینی‌گیم",
        _subRound,
        TotalSubRounds,
        IsCompleted,
        !IsCompleted,
        _phase == "DECIDE" ? "اجرای مرحله بعدی گاوصندوق 🔓" : (_subRound < TotalSubRounds ? "سرقت دوم 🏦" : "پایان بازی 🏆"),
        $"💰 غنیمت فعلی برای فرار: +{StepLoot[_step]} | مرحله بعد: +{StepLoot[Math.Min(_step + 1, StepLoot.Length - 1)]}",
        $"🚨 احتمال رسیدن پلیس در صورت ماندن: {StepPoliceRiskPct[_step]}%",
        StepPoliceRiskPct[_step],
        100,
        "سطح خطر آژیر پلیس 🚔",
        ActiveRobbers,
        _stepChoices.Keys.ToList(),
        [],
        [],
        _players.Select(id => new ArcadePublicItem(
            id.ToString(),
            _names[id],
            _escapedThisRaid.Contains(id) ? "🏃 با غنیمت فرار کرد" : _forfeitedThisRaid.Contains(id) ? "⚡ قطع شد (۰ غنیمت)" : "💰 هنوز داخل گاوصندوق است",
            $"{_scores[id]} pts",
            !_escapedThisRaid.Contains(id) && !_forfeitedThisRaid.Contains(id))).ToList(),
        _highlights.ToList(),
        new Dictionary<Guid, decimal>(_scores));

    public ArcadePrivateSnapshot GetPrivateSnapshot(Guid playerId)
    {
        var escaped = _escapedThisRaid.Contains(playerId);
        var forfeited = _forfeitedThisRaid.Contains(playerId);
        var cur = _stepChoices.TryGetValue(playerId, out var c)
            ? (c == "ESCAPE" ? $"🏃 فرار با +{StepLoot[_step]}" : "💰 بمون و بیشتر ببر!")
            : null;
        return new(
            playerId,
            escaped ? "🏃 سالم خارج شدی!" : forfeited ? "⚡ از این سرقت خارج شدی (۰ غنیمت)" : "🎭 داخل گاوصندوق هستی",
            $"غنیمت امن همین الان: +{StepLoot[_step]}",
            $"اگر بمونی و پلیس نرسه، طبقه بعد +{StepLoot[Math.Min(_step + 1, StepLoot.Length - 1)]} می‌گیری (ریسک پلیس: {StepPoliceRiskPct[_step]}%).",
            _phase == "DECIDE" && !escaped && !forfeited,
            "تصمیم تو در این ثانیه:",
            "CHOICE",
            null,
            null,
            null,
            [
                new("ESCAPE", $"🏃 فرار با +{StepLoot[_step]} امن", "امتیازت همین الان قطعی می‌شود", "success"),
                new("STAY", $"💰 بمون و طمع کن! (خطر {StepPoliceRiskPct[_step]}%)", "یا غنیمت بزرگ‌تر یا دستگیری!", "danger")
            ],
            [],
            cur);
    }

    public IReadOnlyDictionary<Guid, decimal?> GetFinalRawScores() =>
        _players.ToDictionary(id => id, id => _participatedPlayers.Contains(id) ? (decimal?)_scores[id] : null);
}

// =========================================================================
// 11. Mexican Standoff (نشانه‌گیری نهایی)
// =========================================================================
public sealed class MexicanStandoffGame : IPartyArcadeGame
{
    public ArcadeGameKind Kind => ArcadeGameKind.MexicanStandoff;
    public bool IsCompleted => _phase == "COMPLETED";

    private readonly IReadOnlyList<Guid> _players;
    private readonly IReadOnlyDictionary<Guid, string> _names;
    private readonly HashSet<Guid> _activePlayers;
    private readonly HashSet<Guid> _participatedPlayers = [];
    private readonly Dictionary<Guid, decimal> _scores = [];
    private readonly Dictionary<Guid, (string Action, Guid? Target)> _moves = [];
    private readonly List<string> _highlights = [];

    private int _subRound = 1;
    private const int TotalSubRounds = 2;
    private string _phase = "AIM"; // AIM -> RESOLVE -> COMPLETED

    public MexicanStandoffGame(IReadOnlyList<Guid> players, IReadOnlyDictionary<Guid, string> names)
    {
        _players = players;
        _names = names;
        _activePlayers = [.. players];
        foreach (var p in players) _scores[p] = 0m;
    }

    public (int? Seconds, string? Label) GetCurrentPhaseTimer() => _phase switch
    {
        "AIM" => (25, "انتخاب حرکت: شلیک، سپر یا غارت"),
        "RESOLVE" => (10, "نتیجه نشانه‌گیری"),
        _ => (null, null)
    };

    public void SubmitAction(ArcadeActionInput input)
    {
        if (!_scores.ContainsKey(input.PlayerId))
            throw new DomainException("بازیکن در این بازی نیست.");
        if (_phase != "AIM")
            throw new DomainException("الان زمان انتخاب حرکت نیست.");
        if (input.Choice is not ("SHOOT" or "SHIELD" or "LOOT"))
            throw new DomainException("حرکت نامعتبر است.");
        if (input.Choice == "SHOOT" &&
            (!input.TargetPlayerId.HasValue ||
             input.TargetPlayerId.Value == input.PlayerId ||
             !_scores.ContainsKey(input.TargetPlayerId.Value)))
            throw new DomainException("برای شلیک باید یک بازیکن معتبر حاضر در مسابقه را انتخاب کنی.");

        _moves[input.PlayerId] = (input.Choice, input.Choice == "SHOOT" ? input.TargetPlayerId : null);
        _participatedPlayers.Add(input.PlayerId);
        if (_activePlayers.Count > 0 && _activePlayers.All(_moves.ContainsKey))
            ResolveStandoff();
    }

    public void SetActivePlayers(IReadOnlyCollection<Guid> activePlayerIds)
    {
        _activePlayers.Clear();
        foreach (var id in activePlayerIds.Where(_scores.ContainsKey)) _activePlayers.Add(id);
        if (_phase == "AIM" && _activePlayers.Count > 0 && _activePlayers.All(_moves.ContainsKey))
            ResolveStandoff();
    }

    private void ResolveStandoff()
    {
        _highlights.Clear();
        var shotCounts = _players.ToDictionary(id => id, _ => 0);

        foreach (var (_, move) in _moves)
        {
            if (move.Action == "SHOOT" && move.Target.HasValue && shotCounts.ContainsKey(move.Target.Value))
                shotCounts[move.Target.Value]++;
        }

        var survivingLooters = new List<Guid>();
        foreach (var pid in _players)
        {
            var move = _moves.GetValueOrDefault(pid, (Action: "SHIELD", Target: (Guid?)null));
            var hits = shotCounts[pid];

            if (move.Action == "SHIELD")
            {
                if (hits > 0)
                {
                    var bonus = 45m + hits * 15m;
                    _scores[pid] += bonus;
                    _highlights.Add($"🛡️ {_names[pid]} با سپر جلوی {hits} شلیک رو گرفت! (+{bonus})");
                }
                else
                {
                    _scores[pid] += 15m;
                }
            }
            else if (move.Action == "LOOT")
            {
                if (hits > 0)
                    _highlights.Add($"💥 {_names[pid]} موقع غارت تیر خورد و زمین افتاد! (0)");
                else
                    survivingLooters.Add(pid);
            }
            else if (move.Action == "SHOOT" && move.Target.HasValue)
            {
                var targetMove = _moves.GetValueOrDefault(move.Target.Value, (Action: "SHIELD", Target: (Guid?)null));
                if (targetMove.Action != "SHIELD")
                {
                    _scores[pid] += 45m;
                    _highlights.Add($"🎯 {_names[pid]} دقیق به {_names[move.Target.Value]} شلیک کرد! (+45)");
                }
                else
                {
                    _highlights.Add($"❌ تیر {_names[pid]} به سپر {_names[move.Target.Value]} خورد!");
                }
            }
        }

        if (survivingLooters.Count > 0)
        {
            var potShare = Math.Round(150m / survivingLooters.Count, 1);
            foreach (var l in survivingLooters) _scores[l] += potShare;
            _highlights.Insert(0, $"💰 غارتگران جان‌به‌دربرده ({string.Join("، ", survivingLooters.Select(id => _names[id]))}) صندوق ۱۵۰ امتیازی رو بردند! (+{potShare} هر نفر)");
        }
        else
        {
            _highlights.Insert(0, "🏜️ هیچ‌کس سالم به صندوق طلا نرسید!");
        }

        _phase = "RESOLVE";
    }

    public void AdvanceByHost()
    {
        if (_phase == "AIM") { ResolveStandoff(); return; }
        if (_phase == "RESOLVE")
        {
            if (_subRound < TotalSubRounds)
            {
                _subRound++;
                _moves.Clear();
                _phase = "AIM";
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
        "🔫 نشانه‌گیری نهایی (Standoff)",
        "صندوق ۱۵۰ امتیازی وسط میدانه! شلیک می‌کنی، سپر می‌گیری یا می‌پری روی طلاها؟",
        _phase,
        _phase == "AIM" ? $"دور {_subRound}: همه هم‌زمان نشانه می‌گیرند..." : _phase == "RESOLVE" ? "شلیک و دود باروت!" : "پایان دوئل",
        _subRound,
        TotalSubRounds,
        IsCompleted,
        !IsCompleted,
        _phase == "AIM" ? "آتش! نمایش نتایج 🔥" : (_subRound < TotalSubRounds ? "دور دوم دوئل 🔫" : "پایان بازی 🏆"),
        "💰 صندوق ۱۵۰ امتیازی وسط میدانه!",
        "غارت بدون تیر خوردن = سهم صندوق | سپر در برابر تیر = +۴۵ پایه و +۱۵ به ازای هر تیر | شلیک موفق = +۴۵",
        _moves.Count,
        _players.Count,
        "حرکات قفل‌شده",
        _players,
        _moves.Keys.ToList(),
        [],
        [],
        [],
        _highlights.ToList(),
        new Dictionary<Guid, decimal>(_scores));

    public ArcadePrivateSnapshot GetPrivateSnapshot(Guid playerId)
    {
        string? cur = null;
        if (_moves.TryGetValue(playerId, out var m))
        {
            cur = m.Action switch
            {
                "SHOOT" => $"🎯 شلیک به {_names[m.Target!.Value]}",
                "SHIELD" => "🛡️ سپر دفاعی",
                _ => "💰 غارت صندوق طلا"
            };
        }

        return new(
            playerId,
            "🤠 دوئل‌باز",
            "انتخاب مخفی این دور",
            "اگر «شلیک» می‌کنی باید هدف را هم انتخاب کنی!",
            _phase == "AIM",
            "حرکتت رو انتخاب کن:",
            "CHOICE_WITH_OPTIONAL_TARGET",
            null,
            null,
            null,
            [
                new("LOOT", "💰 غارت صندوق طلا", "اگر تیر نخوری سهم صندوق ۱۵۰ امتیازی مال توئه!", "secondary"),
                new("SHIELD", "🛡️ سپر گرفتن", "اگر بهت شلیک بشه +۴۵ پایه و +۱۵ به ازای هر تیر می‌گیری!", "success"),
                new("SHOOT", "🎯 شلیک به هدف", "یک نفر رو انتخاب کن و بهش شلیک کن (+45)", "danger")
            ],
            _players.Where(id => id != playerId).ToList(),
            cur);
    }

    public IReadOnlyDictionary<Guid, decimal?> GetFinalRawScores() =>
        _players.ToDictionary(id => id, id => _participatedPlayers.Contains(id) ? (decimal?)_scores[id] : null);
}

// =========================================================================
// 12. Pirate's Split (تقسیم غنیمت)
// =========================================================================
public sealed class PiratesSplitGame : IPartyArcadeGame
{
    public ArcadeGameKind Kind => ArcadeGameKind.PiratesSplit;
    public bool IsCompleted => _phase == "COMPLETED";

    private readonly IReadOnlyList<Guid> _players;
    private readonly IReadOnlyDictionary<Guid, string> _names;
    private readonly HashSet<Guid> _activePlayers;
    private readonly HashSet<Guid> _participatedPlayers = [];
    private readonly List<Guid> _captains;
    private readonly Dictionary<Guid, decimal> _scores = [];
    private Dictionary<Guid, int> _proposal = [];
    private readonly Dictionary<Guid, string> _crewVotes = []; // APPROVE or MUTINY
    private readonly List<string> _highlights = [];

    private int _subRound = 1;
    private const int TotalSubRounds = 2;
    private string _phase = "PROPOSE"; // PROPOSE -> VOTE -> RESULT -> COMPLETED

    public PiratesSplitGame(IReadOnlyList<Guid> players, IReadOnlyDictionary<Guid, string> names, int seed)
    {
        _players = players;
        _names = names;
        _activePlayers = [.. players];
        var rng = new Random(seed);
        _captains = players.OrderBy(_ => rng.Next()).Take(TotalSubRounds).ToList();
        foreach (var p in players) _scores[p] = 0m;
        ResetDefaultProposal();
    }

    private Guid CaptainId => _captains[Math.Min(_subRound - 1, _captains.Count - 1)];
    private List<Guid> CrewIds => _players.Where(id => id != CaptainId).ToList();

    private void ResetDefaultProposal()
    {
        _crewVotes.Clear();
        _proposal = _players.ToDictionary(id => id, _ => 0);
        var equal = 100 / _players.Count;
        var rem = 100 - equal * _players.Count;
        foreach (var p in _players) _proposal[p] = equal;
        _proposal[CaptainId] += rem;
    }

    public (int? Seconds, string? Label) GetCurrentPhaseTimer() => _phase switch
    {
        "PROPOSE" => (30, $"کاپیتان {_names[CaptainId]} در حال تقسیم ۱۰۰ سکه"),
        "VOTE" => (22, "رأی‌گیری خدمه: تأیید یا شورش!"),
        "RESULT" => (10, "نتیجه تقسیم غنیمت"),
        _ => (null, null)
    };

    public void SubmitAction(ArcadeActionInput input)
    {
        if (!_scores.ContainsKey(input.PlayerId))
            throw new DomainException("بازیکن در این بازی نیست.");
        if (_phase == "PROPOSE")
        {
            if (input.PlayerId != CaptainId)
                throw new DomainException("فقط کاپیتان این دور گنج را تقسیم می‌کند!");
            if (input.SplitMap is null || input.SplitMap.Count == 0)
                throw new DomainException("جدول تقسیم سکه ارسال نشده است.");
            if (input.SplitMap.Keys.Any(id => !_scores.ContainsKey(id)))
                throw new DomainException("شناسه بازیکن نامعتبر در جدول تقسیم وجود دارد.");

            long total = 0L;
            var clean = new Dictionary<Guid, int>();
            foreach (var pid in _players)
            {
                var v = input.SplitMap.GetValueOrDefault(pid, 0);
                if (v < 0 || v > 100)
                    throw new DomainException("سهم هر بازیکن باید بین ۰ تا ۱۰۰ سکه باشد.");
                clean[pid] = v;
                total += v;
            }
            if (total != 100L)
                throw new DomainException($"جمع سکه‌های تقسیم‌شده باید دقیقاً ۱۰۰ باشد (فعلی: {total}).");

            _proposal = clean;
            _participatedPlayers.Add(input.PlayerId);
            _phase = "VOTE";
            return;
        }

        if (_phase == "VOTE")
        {
            if (input.PlayerId == CaptainId)
                throw new DomainException("کاپیتان رأی نمی‌دهد؛ باید خدمه را قانع کند!");
            if (input.Choice is not ("APPROVE" or "MUTINY"))
                throw new DomainException("رأی باید تأیید یا شورش باشد.");

            _crewVotes[input.PlayerId] = input.Choice;
            _participatedPlayers.Add(input.PlayerId);
            var activeCrew = CrewIds.Where(_activePlayers.Contains).ToList();
            if (activeCrew.Count > 0 && activeCrew.All(_crewVotes.ContainsKey))
                ResolveMutiny();
        }
    }

    public void SetActivePlayers(IReadOnlyCollection<Guid> activePlayerIds)
    {
        _activePlayers.Clear();
        foreach (var id in activePlayerIds.Where(_scores.ContainsKey)) _activePlayers.Add(id);
        if (_activePlayers.Count == 0) return;

        if (_phase == "PROPOSE" && !_activePlayers.Contains(CaptainId))
        {
            _phase = "VOTE";
            var activeCrewAfter = CrewIds.Where(_activePlayers.Contains).ToList();
            if (activeCrewAfter.Count == 0 || activeCrewAfter.All(_crewVotes.ContainsKey))
                ResolveMutiny();
        }
        else if (_phase == "VOTE")
        {
            var activeCrew = CrewIds.Where(_activePlayers.Contains).ToList();
            if (activeCrew.Count == 0 || activeCrew.All(_crewVotes.ContainsKey))
                ResolveMutiny();
        }
    }

    private void ResolveMutiny()
    {
        _highlights.Clear();
        var approves = _crewVotes.Values.Count(v => v == "APPROVE");
        var mutinies = _crewVotes.Values.Count(v => v == "MUTINY");

        if (approves >= mutinies)
        {
            foreach (var (pid, gold) in _proposal)
                _scores[pid] += gold;
            _highlights.Add($"⚓ تقسیم کاپیتان {_names[CaptainId]} تصویب شد ({approves} موافق در برابر {mutinies} شورش)! سکه‌ها واریز شد.");
        }
        else
        {
            var rebels = _crewVotes.Where(kv => kv.Value == "MUTINY").Select(kv => kv.Key).ToList();
            if (rebels.Count == 0) rebels = CrewIds;
            var share = Math.Round(100m / rebels.Count, 1);
            foreach (var r in rebels) _scores[r] += share;
            _highlights.Add($"🏴‍☠️ شورش موفق! کاپیتان {_names[CaptainId]} به دریا انداخته شد (0) و شورشی‌ها هرکدام +{share} سکه بردند!");
        }

        _phase = "RESULT";
    }

    public void AdvanceByHost()
    {
        if (_phase == "PROPOSE") { _phase = "VOTE"; return; }
        if (_phase == "VOTE") { ResolveMutiny(); return; }
        if (_phase == "RESULT")
        {
            if (_subRound < TotalSubRounds)
            {
                _subRound++;
                ResetDefaultProposal();
                _phase = "PROPOSE";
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
        "🏴‍☠️ تقسیم غنیمت (Pirate's Split)",
        "کاپیتان ۱۰۰ سکه را تقسیم می‌کند؛ اگر خدمه شورش کنند کاپیتان ۰ می‌گیرد و شورشی‌ها گنج را می‌برند!",
        _phase,
        _phase == "PROPOSE" ? $"تقسیم گنج توسط کاپیتان {_names[CaptainId]}" : _phase == "VOTE" ? "رأی‌گیری تأیید یا شورش" : _phase == "RESULT" ? "نتیجه کشتی" : "پایان بازی",
        _subRound,
        TotalSubRounds,
        IsCompleted,
        !IsCompleted,
        _phase == "PROPOSE" ? "ثبت تقسیم فعلی و شروع رأی ⚓" : _phase == "VOTE" ? "شمارش آرای شورش 🏴‍☠️" : (_subRound < TotalSubRounds ? "کاپیتان بعدی ⏭" : "پایان بازی 🏆"),
        $"🏴‍☠️ کاپیتان این دور: {_names[CaptainId]}",
        _phase == "PROPOSE" ? "کاپیتان می‌تونه سهم کلان برداره... ولی باید حداقل نصف خدمه رو راضی نگه داره!" : "پیشنهاد تقسیم ۱۰۰ سکه روی میزه؛ قبول می‌کنی یا شورش؟",
        _phase == "VOTE" ? _crewVotes.Count : 0,
        _phase == "VOTE" ? CrewIds.Count : 1,
        _phase == "VOTE" ? "آرای خدمه" : "وضعیت پیشنهاد",
        _phase == "PROPOSE" ? [CaptainId] : _phase == "VOTE" ? CrewIds : [],
        _phase == "VOTE" ? _crewVotes.Keys.ToList() : [],
        [],
        [],
        _players.Select(id => new ArcadePublicItem(
            id.ToString(),
            $"{_names[id]}{(id == CaptainId ? " 🏴‍☠️ (کاپیتان)" : "")}",
            _phase == "PROPOSE" ? "در انتظار پیشنهاد کاپیتان..." : $"سهم پیشنهادی: {_proposal.GetValueOrDefault(id, 0)} سکه 🪙",
            $"{_scores[id]} pts",
            id == CaptainId)).ToList(),
        _highlights.ToList(),
        new Dictionary<Guid, decimal>(_scores));

    public ArcadePrivateSnapshot GetPrivateSnapshot(Guid playerId)
    {
        var isCaptain = playerId == CaptainId;
        if (_phase == "PROPOSE")
        {
            return new(
                playerId,
                isCaptain ? "🏴‍☠️ تو کاپیتان هستی!" : "⚓ تو عضو خدمه هستی",
                isCaptain ? "۱۰۰ سکه طلا رو بین بازیکن‌ها تقسیم کن!" : $"با کاپیتان {_names[CaptainId]} چونه بزن تا سهم خوب بهت بده!",
                "اگر نصف خدمه رأی تأیید بدن تقسیم اجرا می‌شه؛ وگرنه شورش می‌شه و ۰ می‌گیری!",
                isCaptain,
                "سهم هر بازیکن را تنظیم کن (جمع دقیقاً ۱۰۰):",
                "SPLIT_100",
                0,
                100,
                100,
                [],
                _players.ToList(),
                null);
        }

        if (_phase == "VOTE")
        {
            var myShare = _proposal.GetValueOrDefault(playerId, 0);
            var cur = _crewVotes.TryGetValue(playerId, out var c)
                ? (c == "APPROVE" ? "👍 تأیید" : "🏴‍☠️ شورش!")
                : null;
            return new(
                playerId,
                isCaptain ? "🏴‍☠️ منتظر رأی خدمه..." : $"🪙 سهم پیشنهادی تو: {myShare} سکه",
                isCaptain ? "خدمه رو قانع کن شورش نکنن!" : "این سهم را قبول می‌کنی یا شورش می‌کنی؟",
                "اگر شورش پیروز بشه، ۱۰۰ سکه فقط بین کسانی تقسیم می‌شه که رأی شورش دادند!",
                !isCaptain,
                "رأی تو:",
                "CHOICE",
                null,
                null,
                null,
                [
                    new("APPROVE", $"👍 تأیید تقسیم (گرفتن {myShare} سکه)", null, "success"),
                    new("MUTINY", "🏴‍☠️ شورش علیه کاپیتان!", "اگر اکثریت شورش کنند گنج بین شورشی‌ها تقسیم می‌شه!", "danger")
                ],
                [],
                cur);
        }

        return new(playerId, isCaptain ? "🏴‍☠️ کاپیتان" : "⚓ خدمه", null, null, false, null, null, null, null, null, [], [], null);
    }

    public IReadOnlyDictionary<Guid, decimal?> GetFinalRawScores() =>
        _players.ToDictionary(id => id, id => _participatedPlayers.Contains(id) ? (decimal?)_scores[id] : null);
}

// =========================================================================
// 13. Mystery Swap (تعویض مرموز)
// =========================================================================
public sealed class MysterySwapGame : IPartyArcadeGame
{
    public ArcadeGameKind Kind => ArcadeGameKind.MysterySwap;
    public bool IsCompleted => _phase == "COMPLETED";

    private sealed record BoxContent(string Label, decimal Value, string Emoji);

    private readonly IReadOnlyList<Guid> _players;
    private readonly IReadOnlyDictionary<Guid, string> _names;
    private readonly HashSet<Guid> _activePlayers;
    private readonly HashSet<Guid> _participatedPlayers = [];
    private readonly List<Guid> _turnOrder;
    private readonly Dictionary<Guid, BoxContent> _boxes = [];
    private readonly Dictionary<Guid, decimal> _scores = [];
    private readonly List<string> _highlights = [];

    private int _turnIndex = 0;
    private string _phase = "TURN"; // TURN -> REVEAL -> COMPLETED

    public MysterySwapGame(IReadOnlyList<Guid> players, IReadOnlyDictionary<Guid, string> names, int seed)
    {
        _players = players;
        _names = names;
        _activePlayers = [.. players];
        var rng = new Random(seed);
        _turnOrder = players.OrderBy(_ => rng.Next()).ToList();
        foreach (var p in players) _scores[p] = 0m;

        var guaranteed = new List<BoxContent>
        {
            new("صندوق طلای ناب (+110)", 110m, "👑"),
            new("بمب تله (-15)", -15m, "💣")
        };
        var extraPool = new List<BoxContent>
        {
            new("صندوق زمرد (+80)", 80m, "💎"),
            new("صندوق نقره (+55)", 55m, "🪙"),
            new("صندوق برنز (+35)", 35m, "🥉"),
            new("صندوق پوچ (+10)", 10m, "📦"),
            new("صندوق الماس (+95)", 95m, "✨"),
            new("بمب دوم (-15)", -15m, "💣"),
            new("کیسه سکه (+65)", 65m, "💰"),
            new("صندوق چوبی (+25)", 25m, "🪵")
        };

        var picked = guaranteed
            .Concat(extraPool.OrderBy(_ => rng.Next()).Take(Math.Max(0, players.Count - guaranteed.Count)))
            .OrderBy(_ => rng.Next())
            .ToList();
        for (var i = 0; i < players.Count; i++)
            _boxes[players[i]] = picked[i];
    }

    private Guid CurrentActorId => _turnOrder[Math.Min(_turnIndex, _turnOrder.Count - 1)];

    private void AddHighlight(string text)
    {
        _highlights.Insert(0, text);
        if (_highlights.Count > 10) _highlights.RemoveAt(_highlights.Count - 1);
    }

    public (int? Seconds, string? Label) GetCurrentPhaseTimer() => _phase switch
    {
        "TURN" => (18, $"نوبت {_names[CurrentActorId]}: نگه‌داشتن یا تعویض صندوق"),
        "REVEAL" => (10, "باز شدن تمام صندوق‌ها!"),
        _ => (null, null)
    };

    public void SubmitAction(ArcadeActionInput input)
    {
        if (!_scores.ContainsKey(input.PlayerId))
            throw new DomainException("بازیکن در این بازی نیست.");
        if (_phase != "TURN")
            throw new DomainException("الان نوبت تعویض نیست.");
        if (input.PlayerId != CurrentActorId)
            throw new DomainException("الان نوبت تو نیست!");

        if (input.Choice == "KEEP")
        {
            AddHighlight($"🔒 {_names[input.PlayerId]} لبخند زد و صندوق خودش رو نگه داشت!");
        }
        else if (input.Choice == "SWAP")
        {
            if (!input.TargetPlayerId.HasValue || input.TargetPlayerId.Value == input.PlayerId || !_boxes.ContainsKey(input.TargetPlayerId.Value))
                throw new DomainException("یک بازیکن را برای تعویض اجباری انتخاب کن.");

            var target = input.TargetPlayerId.Value;
            (_boxes[input.PlayerId], _boxes[target]) = (_boxes[target], _boxes[input.PlayerId]);
            AddHighlight($"🔄 {_names[input.PlayerId]} صندوق خودش رو با {_names[target]} عوض کرد!");
        }
        else
        {
            throw new DomainException("حرکت باید نگه داشتن (KEEP) یا تعویض (SWAP) باشد.");
        }

        _participatedPlayers.Add(input.PlayerId);
        AdvancePastDisconnectedTurns();
    }

    private void AdvancePastDisconnectedTurns()
    {
        _turnIndex++;
        while (_turnIndex < _turnOrder.Count && _activePlayers.Count > 0 && !_activePlayers.Contains(_turnOrder[_turnIndex]))
        {
            AddHighlight($"⚡ {_names[_turnOrder[_turnIndex]]} آفلاین است و نوبتش رد شد.");
            _turnIndex++;
        }
        if (_turnIndex >= _turnOrder.Count)
            RevealAllBoxes();
    }

    public void SetActivePlayers(IReadOnlyCollection<Guid> activePlayerIds)
    {
        _activePlayers.Clear();
        foreach (var id in activePlayerIds.Where(_scores.ContainsKey)) _activePlayers.Add(id);
        if (_phase == "TURN" && _turnIndex < _turnOrder.Count && _activePlayers.Count > 0 && !_activePlayers.Contains(_turnOrder[_turnIndex]))
            AdvancePastDisconnectedTurns();
    }

    private void RevealAllBoxes()
    {
        foreach (var (pid, box) in _boxes)
            _scores[pid] = box.Value;
        AddHighlight("🎉 همه صندوق‌ها باز شدند! ببین کی طلا برد و کی بمب نصیبش شد!");
        _phase = "REVEAL";
    }

    public void AdvanceByHost()
    {
        if (_phase == "TURN")
        {
            AddHighlight($"⏱ {_names[CurrentActorId]} تصمیم نگرفت و صندوقش را نگه داشت.");
            AdvancePastDisconnectedTurns();
            return;
        }
        if (_phase == "REVEAL")
            _phase = "COMPLETED";
    }

    public void ForceTimeoutAdvance() => AdvanceByHost();

    public ArcadePublicSnapshot GetPublicSnapshot() => new(
        Kind,
        "🎁 تعویض مرموز (Mystery Swap)",
        "فقط خودت داخل صندوقت رو می‌بینی! با پوکرفیس بلوف بزن و در نوبتت صندوقت رو نگه دار یا عوض کن!",
        _phase,
        _phase == "TURN" ? $"نوبت {_turnIndex + 1} از {_turnOrder.Count}: {_names[CurrentActorId]}" : _phase == "REVEAL" ? "افشای صندوق‌ها!" : "پایان مینی‌گیم",
        Math.Min(_turnIndex + 1, _turnOrder.Count),
        _turnOrder.Count,
        IsCompleted,
        !IsCompleted,
        _phase == "TURN" ? "رد کردن این نوبت ⏭" : "پایان بازی و محاسبه امتیاز 🏆",
        _phase == "TURN" ? $"نوبت {_names[CurrentActorId]} برای تصمیم بزرگ!" : "🎁 محتوای واقعی تمام صندوق‌ها:",
        "طلا (+110)، زمرد (+80)، بمب (-15) و... توی صندوق‌ها قایم شدن!",
        _turnIndex,
        _turnOrder.Count,
        "نوبت‌های انجام‌شده",
        _phase == "TURN" ? [CurrentActorId] : [],
        [],
        [],
        [],
        _players.Select(id => new ArcadePublicItem(
            id.ToString(),
            _names[id],
            _phase == "TURN" ? "📦 صندوق مهروموم‌شده" : $"{_boxes[id].Emoji} {_boxes[id].Label}",
            _phase == "TURN" ? (id == CurrentActorId ? "نوبت اوست" : "مخفی") : $"{_scores[id]} pts",
            id == CurrentActorId && _phase == "TURN")).ToList(),
        _highlights.ToList(),
        new Dictionary<Guid, decimal>(_scores));

    public ArcadePrivateSnapshot GetPrivateSnapshot(Guid playerId)
    {
        var box = _boxes[playerId];
        var isMyTurn = _phase == "TURN" && playerId == CurrentActorId;
        return new(
            playerId,
            $"{box.Emoji} صندوق فعلی تو: {box.Label}",
            $"محتوای مخفی صندوق تو: {box.Emoji} {box.Label}",
            box.Value < 0 ? "😱 بمب دستته! سریع با بلوف بندازش به یکی دیگه!" : "😎 اگر صندوقت خوبه، جوری وانمود کن که کسی باهات عوض نکنه!",
            isMyTurn,
            "در نوبتت چه کار می‌کنی؟",
            "CHOICE_WITH_OPTIONAL_TARGET",
            null,
            null,
            null,
            [
                new("KEEP", "🔒 صندوق خودم رو نگه می‌دارم", "تعویضی انجام نمی‌شود", "success"),
                new("SWAP", "🔄 تعویض اجباری با بازیکن انتخابی!", "صندوقت با او جابه‌جا می‌شود", "danger")
            ],
            _players.Where(id => id != playerId).ToList(),
            null);
    }

    public IReadOnlyDictionary<Guid, decimal?> GetFinalRawScores() =>
        _players.ToDictionary(id => id, id => _participatedPlayers.Contains(id) ? (decimal?)_scores[id] : null);
}

// =========================================================================
// 14. Poisoned Chalice (جام زهر)
// =========================================================================
public sealed class PoisonedChaliceGame : IPartyArcadeGame
{
    public ArcadeGameKind Kind => ArcadeGameKind.PoisonedChalice;
    public bool IsCompleted => _phase == "COMPLETED";

    private sealed class DuelPair
    {
        public Guid PoisonerId { get; set; }
        public Guid TasterId { get; set; }
        public string? DiamondCup { get; set; } // "MINE" or "THEIRS"
        public string? BluffHint { get; set; }
        public string? TasterChoice { get; set; } // "DRINK" or "SWAP"
    }

    private readonly IReadOnlyList<Guid> _players;
    private readonly IReadOnlyDictionary<Guid, string> _names;
    private readonly HashSet<Guid> _activePlayers;
    private readonly HashSet<Guid> _participatedPlayers = [];
    private readonly List<DuelPair> _duels = [];
    private Guid? _byePlayerId;
    private readonly Dictionary<Guid, decimal> _scores = [];
    private readonly List<string> _highlights = [];

    private int _subRound = 1; // 1 = Half 1, 2 = Half 2 (roles swapped!)
    private const int TotalSubRounds = 2;
    private string _phase = "POISON"; // POISON -> TASTE -> REVEAL -> COMPLETED

    public PoisonedChaliceGame(IReadOnlyList<Guid> players, IReadOnlyDictionary<Guid, string> names, int seed)
    {
        _players = players;
        _names = names;
        _activePlayers = [.. players];
        var rng = new Random(seed);
        foreach (var p in players) _scores[p] = 0m;

        var shuffled = players.OrderBy(_ => rng.Next()).ToList();
        for (var i = 0; i + 1 < shuffled.Count; i += 2)
        {
            _duels.Add(new DuelPair { PoisonerId = shuffled[i], TasterId = shuffled[i + 1] });
        }
        if (shuffled.Count % 2 == 1)
            _byePlayerId = shuffled[^1];
    }

    public (int? Seconds, string? Label) GetCurrentPhaseTimer() => _phase switch
    {
        "POISON" => (22, "چیدن جام الماس و زهر توسط میزبان‌ها"),
        "TASTE" => (22, "انتخاب نوشیدن یا تعویض جام!"),
        "REVEAL" => (10, "نتیجه نبرد جام زهر"),
        _ => (null, null)
    };

    public void SubmitAction(ArcadeActionInput input)
    {
        if (!_scores.ContainsKey(input.PlayerId))
            throw new DomainException("بازیکن در این بازی نیست.");
        if (_phase == "POISON")
        {
            var duel = _duels.FirstOrDefault(d => d.PoisonerId == input.PlayerId)
                ?? throw new DomainException("در این نیمه تو چشنده هستی؛ منتظر چیدن جام بمان!");
            if (duel.DiamondCup is not null)
                throw new DomainException("جام‌ها قبلاً چیده شده‌اند.");
            if (input.Choice is not ("GIVE_DIAMOND" or "GIVE_POISON"))
                throw new DomainException("انتخاب نامعتبر است.");

            duel.DiamondCup = input.Choice == "GIVE_DIAMOND" ? "THEIRS" : "MINE";
            var rawBluff = string.IsNullOrWhiteSpace(input.Text)
                ? "قسم می‌خورم جام جلوی خودت الماسه! 😇"
                : input.Text.Trim();
            duel.BluffHint = rawBluff.Length > 140 ? rawBluff[..140] : rawBluff;
            _participatedPlayers.Add(input.PlayerId);

            var activePoisoners = _duels.Where(d => _activePlayers.Count == 0 || _activePlayers.Contains(d.PoisonerId)).ToList();
            if (activePoisoners.Count > 0 && activePoisoners.All(d => d.DiamondCup is not null))
                _phase = "TASTE";
            return;
        }

        if (_phase == "TASTE")
        {
            var duel = _duels.FirstOrDefault(d => d.TasterId == input.PlayerId)
                ?? throw new DomainException("الان نوبت انتخاب چشنده‌هاست!");
            if (duel.TasterChoice is not null)
                throw new DomainException("تصمیمت قبلاً ثبت شده است.");
            if (input.Choice is not ("DRINK" or "SWAP"))
                throw new DomainException("انتخاب باید نوشیدن یا تعویض جام باشد.");

            duel.TasterChoice = input.Choice;
            _participatedPlayers.Add(input.PlayerId);
            var activeTasters = _duels.Where(d => _activePlayers.Count == 0 || _activePlayers.Contains(d.TasterId)).ToList();
            if (activeTasters.Count > 0 && activeTasters.All(d => d.TasterChoice is not null))
                ResolveHalf();
        }
    }

    public void SetActivePlayers(IReadOnlyCollection<Guid> activePlayerIds)
    {
        _activePlayers.Clear();
        foreach (var id in activePlayerIds.Where(_scores.ContainsKey)) _activePlayers.Add(id);
        if (_activePlayers.Count == 0) return;

        if (_phase == "POISON")
        {
            var activePoisoners = _duels.Where(d => _activePlayers.Contains(d.PoisonerId)).ToList();
            if (activePoisoners.Count == 0 || activePoisoners.All(d => d.DiamondCup is not null))
            {
                _phase = "TASTE";
                var activeTastersAfter = _duels.Where(d => _activePlayers.Contains(d.TasterId)).ToList();
                if (activeTastersAfter.Count == 0)
                    ResolveHalf();
            }
        }
        else if (_phase == "TASTE")
        {
            var activeTasters = _duels.Where(d => _activePlayers.Contains(d.TasterId)).ToList();
            if (activeTasters.Count == 0 || activeTasters.All(d => d.TasterChoice is not null))
                ResolveHalf();
        }
    }

    private void ResolveHalf()
    {
        _highlights.Clear();
        foreach (var d in _duels)
        {
            var diamondInTheirs = (d.DiamondCup ?? "MINE") == "THEIRS";
            var tasterSwapped = (d.TasterChoice ?? "DRINK") == "SWAP";
            var tasterGotDiamond = tasterSwapped ? !diamondInTheirs : diamondInTheirs;

            if (tasterGotDiamond)
            {
                _scores[d.TasterId] += 65m;
                _scores[d.PoisonerId] += 10m;
                _highlights.Add($"💎 {_names[d.TasterId]} ذهن {_names[d.PoisonerId]} رو خوند و جام الماس رو برداشت! (+65)");
            }
            else
            {
                _scores[d.PoisonerId] += 65m;
                _scores[d.TasterId] += 10m;
                _highlights.Add($"☠️ {_names[d.PoisonerId]} با بلوف عالی جام زهر رو داد به {_names[d.TasterId]}! (+65)");
            }
        }

        if (_byePlayerId.HasValue)
        {
            _scores[_byePlayerId.Value] += 40m;
            if (_participatedPlayers.Count > 0)
                _participatedPlayers.Add(_byePlayerId.Value);
            _highlights.Add($"👑 {_names[_byePlayerId.Value]} این نیمه استراحت سلطنتی داشت (+40).");
        }

        _phase = "REVEAL";
    }

    public void AdvanceByHost()
    {
        if (_phase == "POISON") { _phase = "TASTE"; return; }
        if (_phase == "TASTE") { ResolveHalf(); return; }
        if (_phase == "REVEAL")
        {
            if (_subRound < TotalSubRounds)
            {
                _subRound++;
                foreach (var d in _duels)
                {
                    (d.PoisonerId, d.TasterId) = (d.TasterId, d.PoisonerId);
                    d.DiamondCup = null;
                    d.BluffHint = null;
                    d.TasterChoice = null;
                }
                if (_byePlayerId.HasValue && _duels.Count > 0)
                {
                    var prevBye = _byePlayerId.Value;
                    var swappedOut = _duels[0].PoisonerId;
                    _duels[0].PoisonerId = prevBye;
                    _byePlayerId = swappedOut;
                }
                _phase = "POISON";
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
        "🍷 جام زهر (Poisoned Chalice)",
        "نبرد روانی ۱ به ۱! یکی جام الماس و زهر می‌چیند و بلوف می‌زند؛ دومی یا می‌نوشد یا جام‌ها را عوض می‌کند!",
        _phase,
        _phase == "POISON" ? $"نیمه {_subRound}: چیدن مخفی جام‌ها" : _phase == "TASTE" ? $"نیمه {_subRound}: نوشیدن یا تعویض!" : _phase == "REVEAL" ? "نتیجه جام‌ها" : "پایان بازی",
        _subRound,
        TotalSubRounds,
        IsCompleted,
        !IsCompleted,
        _phase == "POISON" ? "تحویل جام‌ها به چشنده‌ها 🍷" : _phase == "TASTE" ? "نوشیدن و افشای زهر! ☠️" : (_subRound < TotalSubRounds ? "نیمه دوم (تعویض نقش‌ها) 🔄" : "پایان بازی 🏆"),
        _phase == "POISON" ? "میزبان‌ها مخفیانه جام زهر و الماس را می‌چینند..." : _phase == "TASTE" ? "چشنده‌ها! به چشم حریفت نگاه کن: می‌نوشی یا جام‌ها رو عوض می‌کنی؟" : "نتیجه نبرد روانی:",
        "برنده هر نبرد +۶۵ امتیاز می‌گیرد!",
        _phase == "POISON" ? _duels.Count(d => d.DiamondCup is not null) : _duels.Count(d => d.TasterChoice is not null),
        Math.Max(1, _duels.Count),
        "دوئل‌های آماده",
        _phase == "POISON" ? _duels.Select(d => d.PoisonerId).ToList() : _phase == "TASTE" ? _duels.Select(d => d.TasterId).ToList() : [],
        _phase == "POISON"
            ? _duels.Where(d => d.DiamondCup is not null).Select(d => d.PoisonerId).ToList()
            : _duels.Where(d => d.TasterChoice is not null).Select(d => d.TasterId).ToList(),
        [],
        _duels.Select((d, i) => new ArcadePairInfo($"دوئل {i + 1}", [d.PoisonerId, d.TasterId], $"میزبان: {_names[d.PoisonerId]} 🍷 چشنده: {_names[d.TasterId]}")).ToList(),
        [],
        _highlights.ToList(),
        new Dictionary<Guid, decimal>(_scores));

    public ArcadePrivateSnapshot GetPrivateSnapshot(Guid playerId)
    {
        var asPoisoner = _duels.FirstOrDefault(d => d.PoisonerId == playerId);
        var asTaster = _duels.FirstOrDefault(d => d.TasterId == playerId);

        if (_byePlayerId == playerId)
            return new(playerId, "👑 استراحت این نیمه", "تماشاگر ویژه!", "در پایان این نیمه +۴۰ امتیاز خودکار می‌گیری.", false, null, null, null, null, null, [], [], null);

        if (_phase == "POISON" && asPoisoner is not null)
        {
            return new(
                playerId,
                $"🧪 تو میزبان جامی! (حریف: {_names[asPoisoner.TasterId]})",
                "کدوم جام رو بذاری جلوی حریفت؟",
                "یه جمله بلوف هم می‌تونی بفرستی تا گیجش کنی!",
                asPoisoner.DiamondCup is null,
                "محتوای جامی که جلوی حریف می‌گذاری:",
                "CHOICE_AND_TEXT",
                null,
                null,
                null,
                [
                    new("GIVE_DIAMOND", "💎 جام الماس بذار جلوش (زهر برای خودت)", "اگر طمع کنه و عوض کنه می‌بازه!", "success"),
                    new("GIVE_POISON", "☠️ جام زهر بذار جلوش (الماس برای خودت)", "اگر باور کنه و بنوشه می‌بازه!", "danger")
                ],
                [],
                asPoisoner.DiamondCup is not null ? "✅ جام‌ها چیده شدند!" : null);
        }

        if (_phase == "TASTE" && asTaster is not null)
        {
            return new(
                playerId,
                $"🍷 تو چشنده هستی! (میزبان: {_names[asTaster.PoisonerId]})",
                $"پیام حریفت: «{asTaster.BluffHint ?? "بفرما بنوش!"}»",
                "حرفت رو باور می‌کنی و جام خودت رو می‌نوشی، یا جام‌ها رو عوض می‌کنی؟",
                asTaster.TasterChoice is null,
                "تصمیم نهایی تو:",
                "CHOICE",
                null,
                null,
                null,
                [
                    new("DRINK", "🍷 جام جلوی خودم رو می‌نوشم!", null, "primary"),
                    new("SWAP", "🔄 جام‌ها رو عوض کن خودت بخور!", null, "danger")
                ],
                [],
                asTaster.TasterChoice is not null ? "✅ تصمیمت ثبت شد!" : null);
        }

        return new(
            playerId,
            asPoisoner is not null ? "🧪 منتظر تصمیم حریفت..." : "🍷 منتظر چیدن جام‌ها...",
            null,
            null,
            false,
            null,
            null,
            null,
            null,
            null,
            [],
            [],
            null);
    }

    public IReadOnlyDictionary<Guid, decimal?> GetFinalRawScores() =>
        _players.ToDictionary(id => id, id => _participatedPlayers.Contains(id) ? (decimal?)_scores[id] : null);
}

// =========================================================================
// 15. Overloaded Elevator (آسانسور سقوط)
// =========================================================================
public sealed class OverloadedElevatorGame : IPartyArcadeGame
{
    public ArcadeGameKind Kind => ArcadeGameKind.OverloadedElevator;
    public bool IsCompleted => _phase == "COMPLETED";

    private readonly IReadOnlyList<Guid> _players;
    private readonly IReadOnlyDictionary<Guid, string> _names;
    private readonly HashSet<Guid> _activePlayers;
    private readonly HashSet<Guid> _participatedPlayers = [];
    private readonly Dictionary<Guid, decimal> _scores = [];
    private readonly Dictionary<Guid, string> _choices = [];
    private readonly List<string> _highlights = [];

    private int _subRound = 1;
    private const int TotalSubRounds = 2;
    private string _phase = "CHOOSE"; // CHOOSE -> REVEAL -> COMPLETED

    public OverloadedElevatorGame(IReadOnlyList<Guid> players, IReadOnlyDictionary<Guid, string> names)
    {
        _players = players;
        _names = names;
        _activePlayers = [.. players];
        foreach (var p in players) _scores[p] = 0m;
    }

    private int Capacity => Math.Max(2, _players.Count - 2);

    public (int? Seconds, string? Label) GetCurrentPhaseTimer() => _phase switch
    {
        "CHOOSE" => (22, $"آسانسور طبقه {_subRound}: بمونی یا بپری بیرون؟"),
        "REVEAL" => (10, "بسته شدن درِ آسانسور!"),
        _ => (null, null)
    };

    public void SubmitAction(ArcadeActionInput input)
    {
        if (!_scores.ContainsKey(input.PlayerId))
            throw new DomainException("بازیکن در این بازی نیست.");
        if (_phase != "CHOOSE")
            throw new DomainException("الان زمان انتخاب نیست.");
        if (input.Choice is not ("STAY" or "JUMP"))
            throw new DomainException("انتخاب نامعتبر است.");

        _choices[input.PlayerId] = input.Choice;
        _participatedPlayers.Add(input.PlayerId);
        if (_activePlayers.Count > 0 && _activePlayers.All(_choices.ContainsKey))
            ResolveFloor();
    }

    public void SetActivePlayers(IReadOnlyCollection<Guid> activePlayerIds)
    {
        _activePlayers.Clear();
        foreach (var id in activePlayerIds.Where(_scores.ContainsKey)) _activePlayers.Add(id);
        if (_phase == "CHOOSE" && _activePlayers.Count > 0 && _activePlayers.All(_choices.ContainsKey))
            ResolveFloor();
    }

    private void ResolveFloor()
    {
        _highlights.Clear();
        var stayers = _players.Where(id => _choices.GetValueOrDefault(id, "JUMP") == "STAY").ToList();
        var jumpers = _players.Where(id => _choices.GetValueOrDefault(id, "JUMP") == "JUMP").ToList();

        if (stayers.Count <= Capacity)
        {
            foreach (var s in stayers) _scores[s] += 65m;
            foreach (var j in jumpers) _scores[j] += 20m;
            _highlights.Add($"🛗 ظرفیت رعایت شد ({stayers.Count} از {Capacity})! مسافران داخل آسانسور (+65) به سلامت رسیدند!");
            if (jumpers.Count > 0)
                _highlights.Add($"🪂 پرنده‌ها ({string.Join("، ", jumpers.Select(id => _names[id]))}) امتیاز امن +20 گرفتند.");
        }
        else
        {
            foreach (var j in jumpers) _scores[j] += 40m;
            _highlights.Add($"💥 کابل پاره شد!! {stayers.Count} نفر داخل آسانسورِ {Capacity} نفره موندن و همه ۰ گرفتند!");
            if (jumpers.Count > 0)
                _highlights.Add($"🪂 قهرمانان پریده بیرون ({string.Join("، ", jumpers.Select(id => _names[id]))}) +40 امتیاز بقا گرفتند!");
        }

        _phase = "REVEAL";
    }

    public void AdvanceByHost()
    {
        if (_phase == "CHOOSE") { ResolveFloor(); return; }
        if (_phase == "REVEAL")
        {
            if (_subRound < TotalSubRounds)
            {
                _subRound++;
                _choices.Clear();
                _phase = "CHOOSE";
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
        "🛗 آسانسور سقوط (Overloaded Elevator)",
        $"ظرفیت آسانسور فقط {Capacity} نفر است! اگر بیش از {Capacity} نفر بمانند کابل پاره می‌شود و همه داخل آسانسور ۰ می‌گیرند!",
        _phase,
        _phase == "CHOOSE" ? $"طبقه {_subRound}: در حال بسته شدن در..." : _phase == "REVEAL" ? "نتیجه حرکت آسانسور" : "پایان مینی‌گیم",
        _subRound,
        TotalSubRounds,
        IsCompleted,
        !IsCompleted,
        _phase == "CHOOSE" ? "بستن درِ آسانسور 🛗" : (_subRound < TotalSubRounds ? "طبقه بعدی ⏭" : "پایان بازی 🏆"),
        $"⚠️ ظرفیت مجاز این آسانسور: حداکثر {Capacity} نفر از {_players.Count} بازیکن!",
        "بمان داخل (اگر سقوط نکند +65) | بپر بیرون (+20 امن، یا +40 اگر آسانسور سقوط کند!)",
        _choices.Count,
        _players.Count,
        "تصمیم‌های ثبت‌شده",
        _players,
        _choices.Keys.ToList(),
        [],
        [],
        [],
        _highlights.ToList(),
        new Dictionary<Guid, decimal>(_scores));

    public ArcadePrivateSnapshot GetPrivateSnapshot(Guid playerId)
    {
        var cur = _choices.TryGetValue(playerId, out var c)
            ? (c == "STAY" ? "🛗 داخل آسانسور می‌مانم" : "🪂 می‌پرم بیرون!")
            : null;
        return new(
            playerId,
            $"⚠️ ظرفیت مجاز: {Capacity} نفر",
            "تو آسانسور می‌مونی یا می‌پری بیرون؟",
            "اگر همه طمع کنند کابل پاره می‌شه و پرنده‌ها +۴۰ امتیاز می‌برند!",
            _phase == "CHOOSE",
            "تصمیم مخفی تو:",
            "CHOICE",
            null,
            null,
            null,
            [
                new("STAY", "🛗 داخل آسانسور می‌مانم (+65)", $"به شرطی که حداکثر {Capacity} نفر بمانند!", "primary"),
                new("JUMP", "🪂 می‌پرم بیرون (+20 امن / +40 در سقوط)", "ریسک صفر!", "success")
            ],
            [],
            cur);
    }

    public IReadOnlyDictionary<Guid, decimal?> GetFinalRawScores() =>
        _players.ToDictionary(id => id, id => _participatedPlayers.Contains(id) ? (decimal?)_scores[id] : null);
}