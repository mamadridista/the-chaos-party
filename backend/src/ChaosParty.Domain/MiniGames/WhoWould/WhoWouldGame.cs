using ChaosParty.Domain.Exceptions;
using ChaosParty.Domain.Services;

namespace ChaosParty.Domain.MiniGames.WhoWould;

public sealed class WhoWouldGame
{
    public const int TotalQuestions = 3;
    public const decimal ConsensusPredictionWwp = 100m;
    public const decimal SpotlightBonusWwp = 30m;

    public Guid Id { get; }
    public WhoWouldPhase Phase { get; private set; }
    public int CurrentQuestionIndex { get; private set; }
    public WhoWouldPrompt CurrentPrompt => _prompts[CurrentQuestionIndex];

    private readonly List<Guid> _players;
    private readonly List<WhoWouldPrompt> _prompts;

    private readonly Dictionary<Guid, Guid> _currentSelections = [];
    private readonly List<WhoWouldQuestionResult> _questionResults = [];
    private readonly Dictionary<Guid, decimal> _totalWwp = [];
    private readonly HashSet<Guid> _participatedPlayers = [];
    private readonly Dictionary<Guid, decimal> _finalCp = [];

    public IReadOnlyCollection<WhoWouldQuestionResult> QuestionResults => _questionResults.AsReadOnly();
    public IReadOnlyDictionary<Guid, decimal> TotalWwp => _totalWwp;
    public IReadOnlyDictionary<Guid, decimal> FinalCp => _finalCp;

    private WhoWouldGame(IReadOnlyList<Guid> players, IReadOnlyList<WhoWouldPrompt> prompts)
    {
        Id = Guid.NewGuid();
        _players = players.ToList();
        _prompts = prompts.ToList();
        Phase = WhoWouldPhase.QuestionReveal;
        CurrentQuestionIndex = 0;

        foreach (var p in _players)
            _totalWwp[p] = 0m;
    }

    public static WhoWouldGame Create(IReadOnlyList<Guid> activePlayers, IReadOnlyList<WhoWouldPrompt> prompts)
    {
        if (activePlayers.Count < 4 || activePlayers.Count > 10)
            throw new DomainException("Who Would? requires between 4 and 10 active players.");

        if (prompts.Count != TotalQuestions)
            throw new DomainException($"Who Would? requires exactly {TotalQuestions} prompts.");

        return new WhoWouldGame(activePlayers, prompts);
    }

    public void StartSelection()
    {
        EnsurePhase(WhoWouldPhase.QuestionReveal);
        _currentSelections.Clear();
        Phase = WhoWouldPhase.Selection;
    }

    public void SubmitSelection(Guid voterId, Guid targetPlayerId)
    {
        EnsurePhase(WhoWouldPhase.Selection);
        EnsureParticipant(voterId);
        EnsureParticipant(targetPlayerId);

        _currentSelections[voterId] = targetPlayerId;
        _participatedPlayers.Add(voterId);
    }

    /// <summary>
    /// نتیجه سؤال را محاسبه می‌کند. اگر هیچ رأی معتبری ثبت نشده باشد false برمی‌گرداند تا سؤال جایگزین شود.
    /// </summary>
    public bool ResolveCurrentQuestion()
    {
        EnsurePhase(WhoWouldPhase.Selection);

        if (_currentSelections.Count == 0)
            return false;

        var voteCounts = _players.ToDictionary(p => p, _ => 0);
        foreach (var targetId in _currentSelections.Values)
            voteCounts[targetId]++;

        var maxVotes = voteCounts.Values.Max();
        var spotlightWinners = voteCounts
            .Where(kv => kv.Value == maxVotes)
            .Select(kv => kv.Key)
            .ToHashSet();

        // تساوی کامل فقط زمانی اعمال می‌شود که همه بازیکنان بازی رأی داده باشند و هر نفر دقیقاً ۱ رأی آورده باشد
        var isFullSingleVoteTie =
            maxVotes == 1 &&
            _currentSelections.Count == _players.Count &&
            spotlightWinners.Count == _players.Count;

        var consensusAward = isFullSingleVoteTie ? ConsensusPredictionWwp / 2m : ConsensusPredictionWwp;
        var spotlightAward = isFullSingleVoteTie ? 0m : SpotlightBonusWwp;

        foreach (var playerId in _players)
        {
            if (_currentSelections.TryGetValue(playerId, out var selected) && spotlightWinners.Contains(selected))
                _totalWwp[playerId] += consensusAward;

            if (spotlightWinners.Contains(playerId))
                _totalWwp[playerId] += spotlightAward;
        }

        _questionResults.Add(new WhoWouldQuestionResult(
            CurrentQuestionIndex,
            voteCounts,
            spotlightWinners.ToList()));

        Phase = WhoWouldPhase.QuestionResult;
        return true;
    }

    public void ReplaceCurrentPrompt(WhoWouldPrompt replacementPrompt)
    {
        EnsurePhase(WhoWouldPhase.Selection);
        _prompts[CurrentQuestionIndex] = replacementPrompt;
        _currentSelections.Clear();
        Phase = WhoWouldPhase.QuestionReveal;
    }

    public void SkipCurrentQuestion()
    {
        if (Phase == WhoWouldPhase.Completed)
            return;

        _currentSelections.Clear();
        Phase = WhoWouldPhase.QuestionResult;
        AdvanceToNextQuestionOrComplete();
    }

    public void AdvanceToNextQuestionOrComplete()
    {
        EnsurePhase(WhoWouldPhase.QuestionResult);

        if (CurrentQuestionIndex < TotalQuestions - 1)
        {
            CurrentQuestionIndex++;
            Phase = WhoWouldPhase.QuestionReveal;
            return;
        }

        var rawScores = GetFinalRawScores();
        var cpMap = ScoringTable.CalculateRoundCp(rawScores);
        _finalCp.Clear();
        foreach (var (playerId, cp) in cpMap)
            _finalCp[playerId] = cp;

        Phase = WhoWouldPhase.Completed;
    }

    public IReadOnlyDictionary<Guid, decimal?> GetFinalRawScores() =>
        _players.ToDictionary(
            p => p,
            p => _participatedPlayers.Contains(p) ? (decimal?)_totalWwp[p] : null);

    private void EnsureParticipant(Guid playerId)
    {
        if (!_players.Contains(playerId))
            throw new DomainException("Player is not a participant in this mini-game.");
    }

    private void EnsurePhase(WhoWouldPhase expected)
    {
        if (Phase != expected)
            throw new DomainException($"Operation is only allowed in {expected} phase.");
    }
}