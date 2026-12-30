using ChaosParty.Domain.Enums;
using ChaosParty.Domain.Exceptions;

namespace ChaosParty.Domain.Entities;

public class MatchPlayer
{
    public Guid PlayerId { get; private set; }
    public string DisplayName { get; private set; } = string.Empty;
    public MatchPlayerStatus Status { get; private set; }
    public decimal TotalCp { get; private set; }
    public decimal FinalRoundCp { get; private set; }
    public int FirstPlaceCount { get; private set; }
    public int CompletedMissionsCount { get; private set; }
    public bool HasBeenJailed { get; private set; }
    public int JailRoundsRemaining { get; private set; }

    private MatchPlayer()
    {
    }

    internal MatchPlayer(Guid playerId, string displayName)
    {
        if (playerId == Guid.Empty)
            throw new DomainException("Player ID cannot be empty.");

        if (string.IsNullOrWhiteSpace(displayName))
            throw new DomainException("Display name cannot be empty.");

        PlayerId = playerId;
        DisplayName = displayName.Trim();
        Status = MatchPlayerStatus.Active;
        TotalCp = 0m;
    }

    internal void AddCp(decimal amount, bool isFinalRound = false, bool isFirstPlace = false)
    {
        if (amount < 0)
            throw new DomainException("Negative CP is not allowed in MVP.");

        TotalCp += amount;

        if (isFinalRound)
            FinalRoundCp += amount;

        if (isFirstPlace)
            FirstPlaceCount++;
    }

    internal void IncrementCompletedMissions() => CompletedMissionsCount++;

    internal void SendToJail()
    {
        if (HasBeenJailed)
            throw new DomainException("Player can only be jailed once per match.");

        Status = MatchPlayerStatus.Jailed;
        HasBeenJailed = true;
        JailRoundsRemaining = 1;
    }

    internal void ReleaseFromJail()
    {
        if (Status == MatchPlayerStatus.Jailed)
        {
            Status = MatchPlayerStatus.Active;
            JailRoundsRemaining = 0;
        }
    }

    internal void TickJailRound()
    {
        if (Status != MatchPlayerStatus.Jailed)
            return;

        JailRoundsRemaining--;
        if (JailRoundsRemaining <= 0)
        {
            ReleaseFromJail();
        }
    }

    internal void SetDisconnected()
    {
        if (Status == MatchPlayerStatus.Active)
            Status = MatchPlayerStatus.Disconnected;
    }

    internal void Reconnect()
    {
        if (Status == MatchPlayerStatus.Disconnected)
            Status = MatchPlayerStatus.Active;
    }

    internal void Withdraw()
    {
        Status = MatchPlayerStatus.Withdrawn;
    }
}