using ChaosParty.Application.Matches;
using ChaosParty.Application.Realtime;
using ChaosParty.Application.Rooms;
using ChaosParty.Domain.Entities;
using ChaosParty.Domain.Enums;
using ChaosParty.Domain.Exceptions;

namespace ChaosParty.Application.Tests;

public class RoomServiceTests
{
    [Fact]
    public async Task JoinAndReady_ShouldBroadcastRoomUpdatedEvents()
    {
        var repo = new InMemoryRoomRepository();
        var notifier = new FakeGameNotifier();
        var service = new RoomService(repo, notifier);

        var hostId = Guid.NewGuid();
        var room = await service.CreateRoomAsync(hostId, "Mamad");

        var p2 = Guid.NewGuid();
        await service.JoinRoomAsync(room.Code, p2, "Sara");
        await service.SetReadyAsync(room.Id, p2, true);

        Assert.Equal(2, notifier.UpdatedRooms.Count);
        Assert.Equal(2, notifier.UpdatedRooms[^1].Players.Count);
        Assert.Equal(PlayerStatus.Ready, notifier.UpdatedRooms[^1].Players.First(p => p.PlayerId == p2).Status);
    }

    [Fact]
    public async Task LeaveRoom_WhenHostLeaves_ShouldTransferHostAndAllowActiveLookup()
    {
        var repo = new InMemoryRoomRepository();
        var notifier = new FakeGameNotifier();
        var service = new RoomService(repo, notifier);

        var hostId = Guid.NewGuid();
        var p2 = Guid.NewGuid();
        var room = await service.CreateRoomAsync(hostId, "Host");
        await service.JoinRoomAsync(room.Code, p2, "Guest");

        var afterLeave = await service.LeaveRoomAsync(room.Id, hostId);
        Assert.Equal(p2, afterLeave.HostPlayerId);
        Assert.Single(afterLeave.Players);

        var activeForP2 = await service.GetActiveWaitingRoomForPlayerAsync(p2);
        Assert.NotNull(activeForP2);
        Assert.Equal(room.Id, activeForP2!.Id);
    }

    [Fact]
    public async Task JoinRoom_ConcurrentAttemptsNearCapacity_ShouldNeverExceedMaxPlayers()
    {
        var repo = new InMemoryRoomRepository();
        var notifier = new FakeGameNotifier();
        var service = new RoomService(repo, notifier);

        var hostId = Guid.NewGuid();
        var room = await service.CreateRoomAsync(hostId, "Host");

        for (var i = 2; i <= 8; i++)
            await service.JoinRoomAsync(room.Code, Guid.NewGuid(), $"P{i}");

        var attempts = Enumerable.Range(1, 6).Select(idx => Task.Run(async () =>
        {
            try
            {
                await service.JoinRoomAsync(room.Code, Guid.NewGuid(), $"Race-{idx}");
                return true;
            }
            catch (DomainException)
            {
                return false;
            }
        })).ToArray();

        var results = await Task.WhenAll(attempts);
        Assert.Equal(2, results.Count(ok => ok));
        Assert.Equal(4, results.Count(ok => !ok));

        var finalRoom = await service.GetRoomForPlayerAsync(room.Id, hostId);
        Assert.NotNull(finalRoom);
        Assert.Equal(Room.MaxPlayers, finalRoom!.Players.Count);
    }

    [Fact]
    public async Task JoinRoom_ConcurrentSamePlayer_ShouldNotDuplicateMembership()
    {
        var repo = new InMemoryRoomRepository();
        var notifier = new FakeGameNotifier();
        var service = new RoomService(repo, notifier);

        var hostId = Guid.NewGuid();
        var room = await service.CreateRoomAsync(hostId, "Host");
        var samePlayer = Guid.NewGuid();

        var tasks = Enumerable.Range(0, 5)
            .Select(_ => Task.Run(() => service.JoinRoomAsync(room.Code, samePlayer, "SamePlayer")))
            .ToArray();

        await Task.WhenAll(tasks);

        var finalRoom = await service.GetRoomForPlayerAsync(room.Id, hostId);
        Assert.NotNull(finalRoom);
        Assert.Equal(2, finalRoom!.Players.Count);
        Assert.Single(finalRoom.Players, p => p.PlayerId == samePlayer);
    }

    [Fact]
    public async Task RevertStartAsync_WhenRoomIsStarting_ShouldRevertToWaitingAndNotify()
    {
        var repo = new InMemoryRoomRepository();
        var notifier = new FakeGameNotifier();
        var service = new RoomService(repo, notifier);

        var hostId = Guid.NewGuid();
        var room = await service.CreateRoomAsync(hostId, "Host");
        await service.SetReadyAsync(room.Id, hostId, true);
        for (var i = 2; i <= 4; i++)
        {
            var pid = Guid.NewGuid();
            await service.JoinRoomAsync(room.Code, pid, $"P{i}");
            await service.SetReadyAsync(room.Id, pid, true);
        }

        var starting = await service.StartRoomAsync(room.Id, hostId);
        Assert.Equal(RoomStatus.Starting, starting.Status);

        var reverted = await service.RevertStartAsync(room.Id);
        Assert.NotNull(reverted);
        Assert.Equal(RoomStatus.Waiting, reverted!.Status);
        Assert.Equal(RoomStatus.Waiting, notifier.UpdatedRooms[^1].Status);

        await service.StartRoomAsync(room.Id, hostId);
        var entity = await repo.GetByIdAsync(room.Id);
        entity!.MarkInProgress();
        var unchanged = await service.RevertStartAsync(room.Id);
        Assert.Equal(RoomStatus.InProgress, unchanged!.Status);
    }

    internal sealed class InMemoryRoomRepository : IRoomRepository
    {
        private readonly List<Room> _rooms = [];
        private readonly SemaphoreSlim _txLock = new(1, 1);

        public Task<Room?> GetByIdAsync(Guid roomId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_rooms.FirstOrDefault(r => r.Id == roomId));

        public Task<Room?> GetByIdForUpdateAsync(Guid roomId, CancellationToken cancellationToken = default) =>
            GetByIdAsync(roomId, cancellationToken);

        public Task<Room?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
            Task.FromResult(_rooms.FirstOrDefault(r => r.Code == code));

        public Task<Room?> GetByCodeForUpdateAsync(string code, CancellationToken cancellationToken = default) =>
            GetByCodeAsync(code, cancellationToken);

        public Task<Room?> GetActiveWaitingRoomForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_rooms.Where(r => r.Status == RoomStatus.Waiting && r.Players.Any(p => p.Id == playerId)).OrderByDescending(r => r.CreatedAt).FirstOrDefault());

        public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken = default) =>
            Task.FromResult(_rooms.Any(r => r.Code == code));

        public Task AddAsync(Room room, CancellationToken cancellationToken = default)
        {
            _rooms.Add(room);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public async Task<T> ExecuteInTransactionAsync<T>(
            Func<CancellationToken, Task<T>> operation,
            CancellationToken cancellationToken = default)
        {
            await _txLock.WaitAsync(cancellationToken);
            try
            {
                return await operation(cancellationToken);
            }
            finally
            {
                _txLock.Release();
            }
        }

        public Task<int> CloseOrphanedActiveRoomsAsync(CancellationToken cancellationToken = default)
        {
            var count = _rooms.Count(r => r.Status is RoomStatus.Starting or RoomStatus.InProgress);
            return Task.FromResult(count);
        }

        public void ClearTracking()
        {
        }
    }

    internal sealed class FakeGameNotifier : IGameNotifier
    {
        public List<RoomDto> UpdatedRooms { get; } = [];
        public Task NotifyRoomUpdatedAsync(RoomDto room, CancellationToken cancellationToken = default) { UpdatedRooms.Add(room); return Task.CompletedTask; }
        public Task NotifyMatchStartedAsync(Guid roomId, string roomCode, Guid matchId, ActiveMiniGameType miniGame, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyMatchUpdatedAsync(MatchOverviewDto overview, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyTimerUpdatedAsync(PhaseTimerDto timer, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyFindTheSpyStateAsync(FindTheSpyPublicStateDto state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyFindTheSpyPrivateInfoAsync(FindTheSpyPrivateInfoDto privateInfo, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyFakeItStateAsync(FakeItPublicStateDto state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyWhoWouldStateAsync(WhoWouldPublicStateDto state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyArcadePublicStateAsync(ArcadePublicStateDto state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyArcadePrivateStateAsync(ArcadePrivateStateDto state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifySocialPublicStateAsync(SocialPublicStateDto state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifySocialPrivateStateAsync(SocialPrivateStateDto state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyRolePrivateStateAsync(PermanentRolePrivateDto state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyGrandRevealStateAsync(GrandRevealStateDto state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyLiveTauntAsync(LiveTauntDto taunt, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyChatMessageAsync(ChatMessageDto message, IReadOnlyCollection<Guid>? recipientPlayerIds = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}