using ChaosParty.Domain.Entities;
using ChaosParty.Domain.Enums;
using ChaosParty.Domain.Exceptions;

namespace ChaosParty.Domain.Tests;

public class RoomTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);

    private static Room CreateRoom()
    {
        return Room.Create(
            "ABC123",
            Guid.NewGuid(),
            "Host",
            Now);
    }

    private static void AddReadyPlayers(Room room, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var playerId = Guid.NewGuid();

            room.Join(
                playerId,
                $"Player {i + 1}",
                Now);

            room.SetReady(playerId, true);
        }
    }

    [Fact]
    public void Create_ShouldCreateWaitingRoom()
    {
        var room = CreateRoom();

        Assert.Equal(RoomStatus.Waiting, room.Status);
        Assert.Single(room.Players);
        Assert.True(room.Players.First().IsHost);
    }

    [Fact]
    public void Join_ShouldAddPlayer()
    {
        var room = CreateRoom();

        room.Join(Guid.NewGuid(), "Player 2", Now);

        Assert.Equal(2, room.Players.Count);
    }

    [Fact]
    public void Join_ShouldRejectDuplicatePlayer()
    {
        var room = CreateRoom();
        var playerId = Guid.NewGuid();

        room.Join(playerId, "Player 2", Now);

        Assert.Throws<DomainException>(() =>
            room.Join(playerId, "Player 2", Now));
    }

    [Fact]
    public void Join_ShouldRejectEleventhPlayer()
    {
        var room = CreateRoom();

        AddReadyPlayers(room, 9);

        Assert.Throws<DomainException>(() =>
            room.Join(Guid.NewGuid(), "Player 11", Now));
    }

    [Fact]
    public void Start_ShouldRejectNonHost()
    {
        var room = CreateRoom();

        AddReadyPlayers(room, 3);

        Assert.Throws<DomainException>(() =>
            room.Start(Guid.NewGuid()));
    }

    [Fact]
    public void Start_ShouldRejectLessThanFourPlayers()
    {
        var room = CreateRoom();

        room.SetReady(room.HostPlayerId, true);
        AddReadyPlayers(room, 2);

        Assert.Throws<DomainException>(() =>
            room.Start(room.HostPlayerId));
    }

    [Fact]
    public void Start_ShouldRejectWhenPlayerIsNotReady()
    {
        var room = CreateRoom();

        AddReadyPlayers(room, 2);
        room.Join(Guid.NewGuid(), "Player 4", Now);

        room.SetReady(room.HostPlayerId, true);

        Assert.Throws<DomainException>(() =>
            room.Start(room.HostPlayerId));
    }

    [Fact]
    public void Start_ShouldSucceedWhenAllPlayersAreReady()
    {
        var room = CreateRoom();

        AddReadyPlayers(room, 3);
        room.SetReady(room.HostPlayerId, true);

        room.Start(room.HostPlayerId);

        Assert.Equal(RoomStatus.Starting, room.Status);
    }

    [Fact]
    public void MarkInProgress_ShouldChangeRoomStatus()
    {
        var room = CreateRoom();

        AddReadyPlayers(room, 3);
        room.SetReady(room.HostPlayerId, true);

        room.Start(room.HostPlayerId);
        room.MarkInProgress();

        Assert.Equal(RoomStatus.InProgress, room.Status);
    }

    [Fact]
    public void RevertToWaiting_FromStarting_ShouldReturnToWaiting()
    {
        var room = CreateRoom();
        AddReadyPlayers(room, 3);
        room.SetReady(room.HostPlayerId, true);

        room.Start(room.HostPlayerId);
        room.RevertToWaiting();

        Assert.Equal(RoomStatus.Waiting, room.Status);
    }

    [Fact]
    public void RevertToWaiting_FromNonStarting_ShouldThrow()
    {
        var room = CreateRoom();
        Assert.Throws<DomainException>(() => room.RevertToWaiting());

        AddReadyPlayers(room, 3);
        room.SetReady(room.HostPlayerId, true);
        room.Start(room.HostPlayerId);
        room.MarkInProgress();

        Assert.Throws<DomainException>(() => room.RevertToWaiting());
    }

    [Fact]
    public void InvalidLifecycleTransitions_ShouldBeRejected()
    {
        var room = CreateRoom();
        Assert.Throws<DomainException>(() => room.MarkInProgress());
        Assert.Throws<DomainException>(() => room.Complete());

        AddReadyPlayers(room, 3);
        room.SetReady(room.HostPlayerId, true);
        room.Start(room.HostPlayerId);
        Assert.Throws<DomainException>(() => room.Complete());
        Assert.Throws<DomainException>(() => room.Join(Guid.NewGuid(), "Late", Now));
    }

    [Fact]
    public void CreateOrJoin_WithOverlongDisplayName_ShouldThrow()
    {
        var tooLong = new string('A', RoomPlayer.MaxDisplayNameLength + 1);
        Assert.Throws<DomainException>(() => Room.Create("LONG01", Guid.NewGuid(), tooLong, Now));

        var room = CreateRoom();
        Assert.Throws<DomainException>(() => room.Join(Guid.NewGuid(), tooLong, Now));
    }
}