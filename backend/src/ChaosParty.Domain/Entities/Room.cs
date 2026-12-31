using ChaosParty.Domain.Enums;
using ChaosParty.Domain.Exceptions;

namespace ChaosParty.Domain.Entities;

public class Room
{
    public const int MinPlayers = 4;
    public const int MaxPlayers = 10;

    public Guid Id { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public RoomStatus Status { get; private set; }

    public Guid HostPlayerId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    private readonly List<RoomPlayer> _players = [];

    public IReadOnlyCollection<RoomPlayer> Players => _players.AsReadOnly();

    private Room()
    {
    }

    private Room(
        Guid id,
        string code,
        RoomPlayer host,
        DateTimeOffset createdAt)
    {
        Id = id;
        Code = code;
        HostPlayerId = host.Id;
        CreatedAt = createdAt;
        Status = RoomStatus.Waiting;

        _players.Add(host);
    }

    public static Room Create(
        string code,
        Guid hostPlayerId,
        string hostDisplayName,
        DateTimeOffset createdAt)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("Room code cannot be empty.");

        var host = new RoomPlayer(
            hostPlayerId,
            hostDisplayName,
            isHost: true,
            createdAt);

        return new Room(
            Guid.NewGuid(),
            code.Trim().ToUpperInvariant(),
            host,
            createdAt);
    }

    public void Join(
        Guid playerId,
        string displayName,
        DateTimeOffset joinedAt)
    {
        EnsureWaiting();

        if (_players.Any(p => p.Id == playerId))
            throw new DomainException("Player is already in this room.");

        if (_players.Count >= MaxPlayers)
            throw new DomainException("Room is full.");

        var player = new RoomPlayer(
            playerId,
            displayName,
            isHost: false,
            joinedAt);

        _players.Add(player);
    }

    public void SetReady(Guid playerId, bool isReady)
    {
        EnsureWaiting();

        var player = GetPlayer(playerId);

        if (player.IsHost && !isReady)
        {
            player.SetReady(false);
            return;
        }

        player.SetReady(isReady);
    }

    public void Start(Guid requestingPlayerId)
    {
        EnsureWaiting();

        if (requestingPlayerId != HostPlayerId)
            throw new DomainException("Only the host can start the room.");

        if (_players.Count < MinPlayers)
            throw new DomainException(
                $"At least {MinPlayers} players are required.");

        if (_players.Any(p => p.Status != PlayerStatus.Ready))
            throw new DomainException("All players must be ready.");

        Status = RoomStatus.Starting;
    }

    public void RevertToWaiting()
    {
        if (Status != RoomStatus.Starting)
            throw new DomainException("Only a starting room can be reverted to Waiting.");

        Status = RoomStatus.Waiting;
    }

    public void MarkInProgress()
    {
        if (Status != RoomStatus.Starting)
            throw new DomainException(
                "Room must be starting before entering the game.");

        Status = RoomStatus.InProgress;
    }

    public void Complete()
    {
        if (Status != RoomStatus.InProgress)
            throw new DomainException(
                "Only an active match can be completed.");

        Status = RoomStatus.Completed;
    }

    public void ReturnToLobby(Guid requestingPlayerId)
    {
        if (!_players.Any(p => p.Id == requestingPlayerId))
            throw new DomainException("Player not found in this room.");

        if (Status == RoomStatus.Cancelled)
            throw new DomainException("Cancelled room cannot return to lobby.");

        if (Status == RoomStatus.Waiting)
            return;

        Status = RoomStatus.Waiting;
        foreach (var player in _players)
        {
            player.SetReady(false);
        }
    }

    public void Leave(Guid playerId)
    {
        EnsureWaiting();

        var player = GetPlayer(playerId);
        _players.Remove(player);

        if (_players.Count == 0)
        {
            Status = RoomStatus.Cancelled;
            return;
        }

        if (player.Id == HostPlayerId)
        {
            var nextHost = _players.OrderBy(p => p.JoinedAt).First();
            nextHost.SetHost(true);
            HostPlayerId = nextHost.Id;
        }
    }

    public void Cancel(Guid requestingPlayerId)
    {
        EnsureWaiting();

        if (requestingPlayerId != HostPlayerId)
            throw new DomainException("Only the host can cancel the room.");

        Status = RoomStatus.Cancelled;
    }

    private RoomPlayer GetPlayer(Guid playerId)
    {
        return _players.FirstOrDefault(p => p.Id == playerId)
            ?? throw new DomainException("Player not found in this room.");
    }

    private void EnsureWaiting()
    {
        if (Status != RoomStatus.Waiting)
            throw new DomainException(
                "This operation is only allowed while the room is waiting.");
    }
}