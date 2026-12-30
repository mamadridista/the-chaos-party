using ChaosParty.Domain.Enums;
using ChaosParty.Domain.Exceptions;

namespace ChaosParty.Domain.Entities;

public class RoomPlayer
{
    public const int MaxDisplayNameLength = 64;

    public Guid Id { get; private set; }

    public string DisplayName { get; private set; } = string.Empty;

    public bool IsHost { get; private set; }

    public PlayerStatus Status { get; private set; }

    public DateTimeOffset JoinedAt { get; private set; }

    private RoomPlayer()
    {
    }

    internal RoomPlayer(
        Guid id,
        string displayName,
        bool isHost,
        DateTimeOffset joinedAt)
    {
        if (id == Guid.Empty)
            throw new DomainException("Player ID cannot be empty.");

        if (string.IsNullOrWhiteSpace(displayName))
            throw new DomainException("Player name cannot be empty.");

        var cleanName = displayName.Trim();
        if (cleanName.Length > MaxDisplayNameLength)
            throw new DomainException($"Player name cannot exceed {MaxDisplayNameLength} characters.");

        Id = id;
        DisplayName = cleanName;
        IsHost = isHost;
        JoinedAt = joinedAt;
        Status = PlayerStatus.NotReady;
    }

    public void SetReady(bool isReady)
    {
        Status = isReady
            ? PlayerStatus.Ready
            : PlayerStatus.NotReady;
    }

    internal void SetHost(bool isHost)
    {
        IsHost = isHost;
    }
}