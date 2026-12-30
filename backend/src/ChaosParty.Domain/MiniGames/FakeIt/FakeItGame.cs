using ChaosParty.Domain.Exceptions;
using ChaosParty.Domain.Services;

namespace ChaosParty.Domain.MiniGames.FakeIt;

public sealed class FakeItGame
{
    public const int TotalQuestions = 2;
    public const int MinFakeLength = 2;
    public const int MaxFakeLength = 120;
    public const decimal CorrectGuessFp = 100m;
    public const decimal BluffVoteFp = 30m;
    public const decimal MaxBluffFpPerQuestion = 60m;

    public Guid Id { get; }
    public FakeItPhase Phase { get; private set; }
    public int CurrentQuestionIndex { get; private set; }
    public FakeItPrompt CurrentPrompt => _prompts[CurrentQuestionIndex];

    private readonly List<Guid> _players;
    private readonly List<FakeItPrompt> _prompts;

    private readonly Dictionary<Guid, string> _currentSubmissions = [];
    private readonly List<FakeItOption> _currentOptions = [];
    private readonly Dictionary<Guid, Guid> _currentVotes = [];

    private readonly Dictionary<Guid, decimal> _totalFp = [];
    private readonly HashSet<Guid> _participatedPlayers = [];
    private readonly Dictionary<Guid, decimal> _finalCp = [];

    public IReadOnlyCollection<FakeItOption> CurrentOptions => _currentOptions.AsReadOnly();
    public IReadOnlyDictionary<Guid, decimal> TotalFp => _totalFp;
    public IReadOnlyDictionary<Guid, decimal> FinalCp => _finalCp;

    private FakeItGame(IReadOnlyList<Guid> players, IReadOnlyList<FakeItPrompt> prompts)
    {
        Id = Guid.NewGuid();
        _players = players.ToList();
        _prompts = prompts.ToList();
        Phase = FakeItPhase.QuestionReveal;
        CurrentQuestionIndex = 0;

        foreach (var p in _players)
            _totalFp[p] = 0m;
    }

    public static FakeItGame Create(IReadOnlyList<Guid> activePlayers, IReadOnlyList<FakeItPrompt> prompts)
    {
        if (activePlayers.Count < 4 || activePlayers.Count > 10)
            throw new DomainException("Fake It requires between 4 and 10 active players.");

        if (prompts.Count != TotalQuestions)
            throw new DomainException($"Fake It requires exactly {TotalQuestions} prompts.");

        return new FakeItGame(activePlayers, prompts);
    }

    public void StartFakeSubmission()
    {
        EnsurePhase(FakeItPhase.QuestionReveal);
        _currentSubmissions.Clear();
        _currentOptions.Clear();
        _currentVotes.Clear();
        Phase = FakeItPhase.FakeSubmission;
    }

    public void SubmitFakeAnswer(Guid playerId, string fakeText)
    {
        EnsurePhase(FakeItPhase.FakeSubmission);
        EnsureParticipant(playerId);

        if (_currentSubmissions.ContainsKey(playerId))
            throw new DomainException("Player has already submitted a fake answer for this question.");

        var trimmed = fakeText?.Trim() ?? string.Empty;
        if (trimmed.Length < MinFakeLength || trimmed.Length > MaxFakeLength)
            throw new DomainException($"Fake answer must be between {MinFakeLength} and {MaxFakeLength} characters.");

        if (PersianTextNormalizer.Compact(trimmed) == PersianTextNormalizer.Compact(CurrentPrompt.CorrectAnswer))
            throw new DomainException("Fake answer cannot match the correct answer.");

        _currentSubmissions[playerId] = trimmed;
        _participatedPlayers.Add(playerId);
    }

    /// <summary>
    /// Builds deduplicated options. Returns false if fewer than 2 unique fake answers exist (question should be replaced).
    /// </summary>
    public bool BuildOptionsAndStartVoting()
    {
        EnsurePhase(FakeItPhase.FakeSubmission);

        var groupedFakes = _currentSubmissions
            .GroupBy(kv => PersianTextNormalizer.Compact(kv.Value))
            .ToList();

        if (groupedFakes.Count < 2)
            return false;

        _currentOptions.Clear();
        _currentOptions.Add(new FakeItOption(
            Guid.NewGuid(),
            CurrentPrompt.CorrectAnswer,
            IsReal: true,
            AuthorIds: Array.Empty<Guid>()));

        foreach (var group in groupedFakes)
        {
            var displayText = group.First().Value;
            var authors = group.Select(g => g.Key).ToList();
            _currentOptions.Add(new FakeItOption(Guid.NewGuid(), displayText, IsReal: false, authors));
        }

        _currentVotes.Clear();
        Phase = FakeItPhase.Voting;
        return true;
    }

    public void ReplaceCurrentPrompt(FakeItPrompt replacementPrompt)
    {
        EnsurePhase(FakeItPhase.FakeSubmission);
        _prompts[CurrentQuestionIndex] = replacementPrompt;
        _currentSubmissions.Clear();
        _currentOptions.Clear();
        Phase = FakeItPhase.QuestionReveal;
    }

    public void CastVote(Guid voterId, Guid optionId)
    {
        EnsurePhase(FakeItPhase.Voting);
        EnsureParticipant(voterId);

        if (_currentOptions.All(o => o.OptionId != optionId))
            throw new DomainException("Invalid option selected.");

        // رأی به پاسخ خود مجاز است اما در محاسبه امتیاز فریب و تشخیص لحاظ نمی‌شود
        _currentVotes[voterId] = optionId;
        _participatedPlayers.Add(voterId);
    }

    public void ResolveCurrentQuestion()
    {
        EnsurePhase(FakeItPhase.Voting);

        var realOption = _currentOptions.First(o => o.IsReal);
        var optionsById = _currentOptions.ToDictionary(o => o.OptionId);

        // ۱. امتیاز تشخیص پاسخ واقعی
        foreach (var (voterId, optionId) in _currentVotes)
        {
            if (optionId == realOption.OptionId)
                _totalFp[voterId] += CorrectGuessFp;
        }

        // ۲. امتیاز فریب (فقط رأی دیگران، با سقف 60 FP در هر سؤال)
        var bluffVotesPerPlayer = _players.ToDictionary(p => p, _ => 0);

        foreach (var (voterId, optionId) in _currentVotes)
        {
            var option = optionsById[optionId];
            if (option.IsReal)
                continue;

            foreach (var authorId in option.AuthorIds)
            {
                if (authorId != voterId)
                    bluffVotesPerPlayer[authorId]++;
            }
        }

        foreach (var (playerId, otherVotes) in bluffVotesPerPlayer)
        {
            var bluffFp = Math.Min(otherVotes * BluffVoteFp, MaxBluffFpPerQuestion);
            _totalFp[playerId] += bluffFp;
        }

        Phase = FakeItPhase.QuestionResult;
    }

    public void SkipCurrentQuestion()
    {
        if (Phase == FakeItPhase.Completed)
            return;

        _currentSubmissions.Clear();
        _currentOptions.Clear();
        _currentVotes.Clear();
        Phase = FakeItPhase.QuestionResult;
        AdvanceToNextQuestionOrComplete();
    }

    public void AdvanceToNextQuestionOrComplete()
    {
        EnsurePhase(FakeItPhase.QuestionResult);

        if (CurrentQuestionIndex < TotalQuestions - 1)
        {
            CurrentQuestionIndex++;
            Phase = FakeItPhase.QuestionReveal;
            return;
        }

        var rawScores = GetFinalRawScores();
        var cpMap = ScoringTable.CalculateRoundCp(rawScores);
        _finalCp.Clear();
        foreach (var (playerId, cp) in cpMap)
            _finalCp[playerId] = cp;

        Phase = FakeItPhase.Completed;
    }

    public IReadOnlyDictionary<Guid, decimal?> GetFinalRawScores() =>
        _players.ToDictionary(
            p => p,
            p => _participatedPlayers.Contains(p) ? (decimal?)_totalFp[p] : null);

    private void EnsureParticipant(Guid playerId)
    {
        if (!_players.Contains(playerId))
            throw new DomainException("Player is not a participant in this mini-game.");
    }

    private void EnsurePhase(FakeItPhase expected)
    {
        if (Phase != expected)
            throw new DomainException($"Operation is only allowed in {expected} phase.");
    }
}