using ChaosParty.Domain.Exceptions;
using ChaosParty.Domain.Services;

namespace ChaosParty.Domain.MiniGames.FindTheSpy;

public sealed class FindTheSpyGame
{
    public const int TotalClueRounds = 3;
    public const decimal WinningSideCp = 100m;
    public const decimal LosingSideCp = 20m;

    public Guid Id { get; }
    public string SecretWord { get; }
    public string Category { get; }
    public Guid SpyPlayerId { get; }
    public FindTheSpyPhase Phase { get; private set; }
    public FindTheSpyOutcome Outcome { get; private set; }

    public int CurrentClueRound { get; private set; }
    public int CurrentTurnIndex { get; private set; }
    public Guid? CurrentTurnPlayerId =>
        Phase == FindTheSpyPhase.ClueSubmission && CurrentTurnIndex < _turnOrder.Count
            ? _turnOrder[CurrentTurnIndex]
            : null;

    public Guid? AccusedPlayerId { get; private set; }
    public string? SpyGuessText { get; private set; }

    private readonly List<Guid> _turnOrder;
    public IReadOnlyList<Guid> TurnOrder => _turnOrder.AsReadOnly();

    private readonly List<FindTheSpyClue> _clues = [];
    public IReadOnlyCollection<FindTheSpyClue> Clues => _clues.AsReadOnly();

    private readonly Dictionary<Guid, Guid> _votes = [];
    private readonly List<Guid> _runoffCandidates = [];
    public IReadOnlyCollection<Guid> RunoffCandidates => _runoffCandidates.AsReadOnly();

    private readonly Dictionary<Guid, decimal> _cpRewards = [];
    public IReadOnlyDictionary<Guid, decimal> CpRewards => _cpRewards;

    private FindTheSpyGame(
        IReadOnlyList<Guid> playerOrder,
        Guid spyPlayerId,
        string secretWord,
        string category)
    {
        Id = Guid.NewGuid();
        _turnOrder = playerOrder.ToList();
        SpyPlayerId = spyPlayerId;
        SecretWord = secretWord.Trim();
        Category = category.Trim();
        Phase = FindTheSpyPhase.RoleReveal;
        Outcome = FindTheSpyOutcome.None;
    }

    public static FindTheSpyGame Create(
        IReadOnlyList<Guid> activePlayers,
        Guid spyPlayerId,
        string secretWord,
        string category)
    {
        if (activePlayers.Count < 4 || activePlayers.Count > 10)
            throw new DomainException("Find the Spy requires between 4 and 10 active players.");

        if (!activePlayers.Contains(spyPlayerId))
            throw new DomainException("Spy must be one of the active players.");

        if (string.IsNullOrWhiteSpace(secretWord))
            throw new DomainException("Secret word cannot be empty.");

        if (string.IsNullOrWhiteSpace(category))
            throw new DomainException("Category cannot be empty.");

        return new FindTheSpyGame(activePlayers, spyPlayerId, secretWord, category);
    }

    public (bool IsSpy, string Category, string? SecretWord) GetPrivateInfoFor(Guid playerId)
    {
        EnsureParticipant(playerId);
        var isSpy = playerId == SpyPlayerId;
        return (isSpy, Category, isSpy ? null : SecretWord);
    }

    public void StartClueSubmission()
    {
        if (Phase != FindTheSpyPhase.RoleReveal)
            throw new DomainException("Clue submission can only start after RoleReveal.");

        Phase = FindTheSpyPhase.ClueSubmission;
        CurrentClueRound = 1;
        CurrentTurnIndex = 0;
    }

    public void SubmitClue(Guid playerId, string clueText)
    {
        EnsurePhase(FindTheSpyPhase.ClueSubmission);
        EnsureParticipant(playerId);

        if (CurrentTurnPlayerId != playerId)
            throw new DomainException("It is not this player's turn to submit a clue.");

        var normalizedClue = PersianTextNormalizer.Compact(clueText);
        if (normalizedClue.Length < 2)
            throw new DomainException("Clue is too short.");

        var normalizedSecret = PersianTextNormalizer.Compact(SecretWord);
        if (normalizedClue.Contains(normalizedSecret, StringComparison.Ordinal))
            throw new DomainException("Clue cannot contain the secret word.");

        _clues.Add(new FindTheSpyClue(CurrentClueRound, playerId, clueText.Trim(), IsNoResponse: false));
        AdvanceClueTurn();
    }

    public void RecordClueTimeout(Guid playerId)
    {
        EnsurePhase(FindTheSpyPhase.ClueSubmission);

        if (CurrentTurnPlayerId != playerId)
            throw new DomainException("Timeout does not match current turn player.");

        _clues.Add(new FindTheSpyClue(CurrentClueRound, playerId, null, IsNoResponse: true));
        AdvanceClueTurn();
    }

    public bool SkipDisconnectedTurns(IReadOnlySet<Guid> activePlayers)
    {
        if (Phase != FindTheSpyPhase.ClueSubmission || activePlayers.Count == 0)
            return false;

        var skippedAny = false;
        var guard = 0;
        while (Phase == FindTheSpyPhase.ClueSubmission &&
               CurrentTurnPlayerId.HasValue &&
               !activePlayers.Contains(CurrentTurnPlayerId.Value) &&
               guard++ < _turnOrder.Count * TotalClueRounds)
        {
            _clues.Add(new FindTheSpyClue(CurrentClueRound, CurrentTurnPlayerId.Value, null, IsNoResponse: true));
            AdvanceClueTurn();
            skippedAny = true;
        }
        return skippedAny;
    }

    public void EnterVotePreparation()
    {
        EnsurePhase(FindTheSpyPhase.DiscussionAndVoting);
        Phase = FindTheSpyPhase.VotePreparation;
    }

    public void CastVote(Guid voterId, Guid targetPlayerId)
    {
        if (Phase is not (FindTheSpyPhase.DiscussionAndVoting or FindTheSpyPhase.VotePreparation or FindTheSpyPhase.RunoffVoting))
            throw new DomainException("Voting is not open in the current phase.");

        EnsureParticipant(voterId);
        EnsureParticipant(targetPlayerId);

        if (voterId == targetPlayerId)
            throw new DomainException("Players cannot vote for themselves.");

        if (Phase == FindTheSpyPhase.RunoffVoting && !_runoffCandidates.Contains(targetPlayerId))
            throw new DomainException("Target is not a valid runoff candidate.");

        _votes[voterId] = targetPlayerId;
    }

    public void ResolveVoting()
    {
        if (Phase is not (FindTheSpyPhase.VotePreparation or FindTheSpyPhase.RunoffVoting))
            throw new DomainException("Voting can only be resolved from VotePreparation or RunoffVoting.");

        if (_votes.Count == 0)
        {
            CompleteGame(FindTheSpyOutcome.SpyWin);
            return;
        }

        var tally = _votes.Values
            .GroupBy(target => target)
            .Select(g => new { PlayerId = g.Key, Votes = g.Count() })
            .OrderByDescending(x => x.Votes)
            .ToList();

        var maxVotes = tally[0].Votes;
        var topCandidates = tally.Where(x => x.Votes == maxVotes).Select(x => x.PlayerId).ToList();

        if (topCandidates.Count > 1)
        {
            if (Phase == FindTheSpyPhase.VotePreparation)
            {
                _runoffCandidates.Clear();
                _runoffCandidates.AddRange(topCandidates);
                _votes.Clear();
                Phase = FindTheSpyPhase.RunoffVoting;
                return;
            }

            // تساوی مجدد در Runoff -> پیروزی جاسوس
            CompleteGame(FindTheSpyOutcome.SpyWin);
            return;
        }

        AccusedPlayerId = topCandidates[0];

        if (AccusedPlayerId == SpyPlayerId)
        {
            Phase = FindTheSpyPhase.SpyGuess;
        }
        else
        {
            CompleteGame(FindTheSpyOutcome.SpyWin);
        }
    }

    public void SubmitSpyGuess(Guid playerId, string guess)
    {
        EnsurePhase(FindTheSpyPhase.SpyGuess);

        if (playerId != SpyPlayerId)
            throw new DomainException("Only the spy can submit the final guess.");

        SpyGuessText = guess?.Trim();
        var isCorrect = PersianTextNormalizer.Compact(guess) == PersianTextNormalizer.Compact(SecretWord);

        CompleteGame(isCorrect ? FindTheSpyOutcome.SpyWin : FindTheSpyOutcome.CitizensWin);
    }

    public void RecordSpyGuessTimeout()
    {
        EnsurePhase(FindTheSpyPhase.SpyGuess);
        CompleteGame(FindTheSpyOutcome.CitizensWin);
    }

    private void AdvanceClueTurn()
    {
        CurrentTurnIndex++;

        if (CurrentTurnIndex < _turnOrder.Count)
            return;

        if (CurrentClueRound < TotalClueRounds)
        {
            CurrentClueRound++;
            CurrentTurnIndex = 0;
            return;
        }

        Phase = FindTheSpyPhase.DiscussionAndVoting;
    }

    private void CompleteGame(FindTheSpyOutcome outcome)
    {
        Outcome = outcome;
        Phase = FindTheSpyPhase.Completed;
        _cpRewards.Clear();

        foreach (var playerId in _turnOrder)
        {
            var isSpy = playerId == SpyPlayerId;
            var won = (outcome == FindTheSpyOutcome.SpyWin && isSpy) ||
                      (outcome == FindTheSpyOutcome.CitizensWin && !isSpy);

            _cpRewards[playerId] = won ? WinningSideCp : LosingSideCp;
        }
    }

    private void EnsureParticipant(Guid playerId)
    {
        if (!_turnOrder.Contains(playerId))
            throw new DomainException("Player is not a participant in this mini-game.");
    }

    private void EnsurePhase(FindTheSpyPhase expected)
    {
        if (Phase != expected)
            throw new DomainException($"Operation is only allowed in {expected} phase.");
    }
}