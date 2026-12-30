using ChaosParty.Domain.Enums;
using ChaosParty.Domain.Exceptions;
using ChaosParty.Domain.Services;

namespace ChaosParty.Domain.Entities;

public class Match
{
    public const int TotalMainRounds = 6;
    public const int FinalRoundNumber = 7;
    public const int MinConfigurableRounds = 4;
    public const int MaxConfigurableRounds = 10;
    public const int MinActivePlayersToContinue = 2;

    public Guid Id { get; private set; }
    public Guid RoomId { get; private set; }
    public MatchStatus Status { get; private set; }
    public MatchStatus? StatusBeforePause { get; private set; }
    public int TotalRounds { get; private set; }
    public int CurrentRoundNumber { get; private set; }
    public RoundType CurrentRoundType =>
        CurrentRoundNumber <= 0
            ? RoundType.Skill
            : CurrentRoundNumber >= TotalRounds
                ? RoundType.Final
                : (RoundType)(((CurrentRoundNumber - 1) % 6) + 1);
    public int Seed { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    private readonly List<MatchPlayer> _players = [];
    public IReadOnlyCollection<MatchPlayer> Players => _players.AsReadOnly();

    private readonly List<ScoreLedgerEntry> _scoreLedger = [];
    public IReadOnlyCollection<ScoreLedgerEntry> ScoreLedger => _scoreLedger.AsReadOnly();

    private readonly HashSet<int> _resolvedRounds = [];

    private Match()
    {
    }

    private Match(Guid roomId, IEnumerable<RoomPlayer> roomPlayers, int seed, DateTimeOffset startedAt, int totalRounds)
    {
        Id = Guid.NewGuid();
        RoomId = roomId;
        Seed = seed;
        StartedAt = startedAt;
        TotalRounds = totalRounds;
        Status = MatchStatus.Starting;
        CurrentRoundNumber = 0;

        foreach (var rp in roomPlayers)
        {
            _players.Add(new MatchPlayer(rp.Id, rp.DisplayName));
        }
    }

    public static Match CreateFromRoom(
        Room room,
        int seed,
        DateTimeOffset startedAt,
        int totalRounds = FinalRoundNumber)
    {
        if (room.Status != RoomStatus.Starting)
            throw new DomainException("Match can only be created from a room in Starting status.");

        if (room.Players.Count < Room.MinPlayers || room.Players.Count > Room.MaxPlayers)
            throw new DomainException($"Match requires between {Room.MinPlayers} and {Room.MaxPlayers} players.");

        if (totalRounds != 1 && (totalRounds < MinConfigurableRounds || totalRounds > MaxConfigurableRounds))
            throw new DomainException($"Total rounds must be between {MinConfigurableRounds} and {MaxConfigurableRounds}.");

        return new Match(room.Id, room.Players, seed, startedAt, totalRounds);
    }

    public void StartFirstRound()
    {
        if (Status != MatchStatus.Starting)
            throw new DomainException("First round can only start from Starting status.");

        CurrentRoundNumber = 1;
        Status = TotalRounds == 1 ? MatchStatus.FinalActive : MatchStatus.RoundActive;
    }

    public void LockCurrentRound()
    {
        if (Status == MatchStatus.RoundActive)
        {
            Status = MatchStatus.RoundResolving;
            return;
        }

        if (Status == MatchStatus.FinalActive)
        {
            Status = MatchStatus.FinalResolving;
            return;
        }

        throw new DomainException("Only an active round or final can be locked.");
    }

    public void ResolveRoundWithRawScores(
        IReadOnlyDictionary<Guid, decimal?> rawScores,
        DateTimeOffset now)
    {
        var cpAwards = ScoringTable.CalculateRoundCp(rawScores);
        ResolveRoundWithDirectCp(cpAwards, now);
    }

    public void ResolveRoundWithDirectCp(
        IReadOnlyDictionary<Guid, decimal> cpAwards,
        DateTimeOffset now)
    {
        if (Status != MatchStatus.RoundResolving && Status != MatchStatus.FinalResolving)
            throw new DomainException("Round must be in Resolving state.");

        if (_resolvedRounds.Contains(CurrentRoundNumber))
            throw new DomainException("This round has already been resolved.");

        var maxCp = cpAwards.Values.DefaultIfEmpty(0m).Max();
        var isFinal = CurrentRoundNumber >= TotalRounds;

        foreach (var (playerId, rawCp) in cpAwards)
        {
            var cp = Math.Max(0m, Math.Round(rawCp, 1));
            var player = GetPlayer(playerId);
            if (player.Status == MatchPlayerStatus.Withdrawn || cp <= 0)
                continue;

            var isFirstPlace = !isFinal && maxCp > 0 && rawCp == maxCp;
            player.AddCp(cp, isFinalRound: isFinal, isFirstPlace: isFirstPlace);

            _scoreLedger.Add(new ScoreLedgerEntry(
                Id,
                playerId,
                CurrentRoundNumber,
                cp,
                isFinal ? "FINAL_ROUND" : $"ROUND_{CurrentRoundNumber}_RANK",
                now));
        }

        _resolvedRounds.Add(CurrentRoundNumber);

        foreach (var player in _players.Where(p => p.Status == MatchPlayerStatus.Jailed))
        {
            player.TickJailRound();
        }

        if (isFinal)
        {
            Status = MatchStatus.Completed;
            CompletedAt = now;
        }
        else
        {
            Status = MatchStatus.RoundResults;
        }
    }

    public void ApplyBonusCp(
        Guid playerId,
        decimal amount,
        string reason,
        DateTimeOffset now,
        bool completedMission = false)
    {
        if (Status is MatchStatus.Completed or MatchStatus.Cancelled)
            throw new DomainException("Cannot apply bonus CP to a finished match.");

        if (amount <= 0)
            throw new DomainException("Bonus CP amount must be positive.");

        var player = GetPlayer(playerId);
        if (player.Status == MatchPlayerStatus.Withdrawn)
            return;

        player.AddCp(amount, isFinalRound: CurrentRoundNumber >= TotalRounds, isFirstPlace: false);

        if (completedMission)
            player.IncrementCompletedMissions();

        _scoreLedger.Add(new ScoreLedgerEntry(
            Id,
            playerId,
            CurrentRoundNumber,
            amount,
            reason,
            now));
    }

    /// <summary>
    /// Used exclusively during the Grand Reveal ceremony after the final round completes
    /// to award match-long secret mission and role-guessing bonuses without polluting FinalRoundCp.
    /// </summary>
    public void ApplyEndgameBonusCp(
        Guid playerId,
        decimal amount,
        string reason,
        DateTimeOffset now,
        bool completedMission = false)
    {
        if (Status == MatchStatus.Cancelled)
            throw new DomainException("Cannot apply endgame bonus CP to a cancelled match.");

        if (amount <= 0)
            return;

        var player = GetPlayer(playerId);
        if (player.Status == MatchPlayerStatus.Withdrawn)
            return;

        player.AddCp(amount, isFinalRound: false, isFirstPlace: false);

        if (completedMission)
            player.IncrementCompletedMissions();

        _scoreLedger.Add(new ScoreLedgerEntry(
            Id,
            playerId,
            CurrentRoundNumber,
            amount,
            reason,
            now));
    }

    public void AdvanceToNextStage()
    {
        if (Status != MatchStatus.RoundResults)
            throw new DomainException("Can only advance from RoundResults state.");

        if (CurrentRoundNumber < TotalRounds - 1)
        {
            CurrentRoundNumber++;
            Status = MatchStatus.RoundActive;
            return;
        }

        foreach (var player in _players.Where(p => p.Status == MatchPlayerStatus.Jailed))
        {
            player.ReleaseFromJail();
        }

        CurrentRoundNumber = TotalRounds;
        Status = MatchStatus.FinalActive;
    }

    public void JailPlayer(Guid playerId)
    {
        if (Status != MatchStatus.RoundResolving)
            throw new DomainException("Players can only be jailed during round resolution.");

        var player = GetPlayer(playerId);
        player.SendToJail();
    }

    public void MarkPlayerDisconnected(Guid playerId)
    {
        var player = GetPlayer(playerId);
        player.SetDisconnected();
        CheckMinimumActivePlayers();
    }

    public void ReconnectPlayer(Guid playerId)
    {
        var player = GetPlayer(playerId);
        player.Reconnect();

        if (Status == MatchStatus.Paused && CountActivePlayers() >= MinActivePlayersToContinue && StatusBeforePause.HasValue)
        {
            Status = StatusBeforePause.Value;
            StatusBeforePause = null;
        }
    }

    public void WithdrawPlayer(Guid playerId)
    {
        var player = GetPlayer(playerId);
        player.Withdraw();
        CheckMinimumActivePlayers();
    }

    public IReadOnlyList<MatchPlayer> GetFinalLeaderboard()
    {
        return _players
            .Where(p => p.Status != MatchPlayerStatus.Withdrawn)
            .OrderByDescending(p => p.TotalCp)
            .ThenByDescending(p => p.FinalRoundCp)
            .ThenByDescending(p => p.FirstPlaceCount)
            .ThenByDescending(p => p.CompletedMissionsCount)
            .ToList();
    }

    private void CheckMinimumActivePlayers()
    {
        if (Status is MatchStatus.Completed or MatchStatus.Cancelled or MatchStatus.Paused)
            return;

        if (CountActivePlayers() < MinActivePlayersToContinue)
        {
            StatusBeforePause = Status;
            Status = MatchStatus.Paused;
        }
    }

    private int CountActivePlayers() =>
        _players.Count(p => p.Status is MatchPlayerStatus.Active or MatchPlayerStatus.Jailed);

    private MatchPlayer GetPlayer(Guid playerId) =>
        _players.FirstOrDefault(p => p.PlayerId == playerId)
        ?? throw new DomainException("Player not found in this match.");
}