using ChaosParty.Domain.Exceptions;

namespace ChaosParty.Domain.Social;

public sealed class ChaosVoteSession
{
    public Guid Id { get; }
    public int RoundNumber { get; }
    public IReadOnlyList<string> Options { get; }
    public bool IsResolved { get; private set; }
    public string? WinningOption { get; private set; }

    private readonly HashSet<Guid> _eligibleVoters;
    private readonly Dictionary<Guid, string> _votes = [];

    public ChaosVoteSession(int roundNumber, IEnumerable<Guid> eligibleVoters, IReadOnlyList<string> options)
    {
        if (options.Count < 2)
            throw new DomainException("Chaos Vote requires at least 2 options.");

        Id = Guid.NewGuid();
        RoundNumber = roundNumber;
        _eligibleVoters = eligibleVoters.ToHashSet();
        Options = options;
    }

    public void CastVote(Guid voterId, string option)
    {
        if (IsResolved)
            throw new DomainException("Chaos Vote has already been resolved.");

        if (!_eligibleVoters.Contains(voterId))
            throw new DomainException("Player is not eligible to vote.");

        if (!Options.Contains(option))
            throw new DomainException("Invalid Chaos Vote option.");

        _votes[voterId] = option;
    }

    public string Resolve(int deterministicSeed)
    {
        if (IsResolved)
            throw new DomainException("Chaos Vote has already been resolved.");

        List<string> topOptions;

        if (_votes.Count == 0)
        {
            topOptions = Options.ToList();
        }
        else
        {
            var tally = _votes.Values
                .GroupBy(o => o)
                .Select(g => new { Option = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count)
                .ToList();

            var maxVotes = tally[0].Count;
            topOptions = tally.Where(x => x.Count == maxVotes).Select(x => x.Option).ToList();
        }

        if (topOptions.Count == 1)
        {
            WinningOption = topOptions[0];
        }
        else
        {
            var rng = new Random(deterministicSeed);
            WinningOption = topOptions[rng.Next(topOptions.Count)];
        }

        IsResolved = true;
        return WinningOption;
    }
}