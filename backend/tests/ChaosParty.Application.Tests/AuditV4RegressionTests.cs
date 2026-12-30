using ChaosParty.Application.Rooms;
using ChaosParty.Domain.Entities;
using ChaosParty.Domain.MiniGames.WhoWould;

namespace ChaosParty.Application.Tests;

public class AuditV4RegressionTests
{
    [Fact]
    public void WhoWould_PartialParticipationSingleVotes_ShouldNotTriggerFullTiePenalty()
    {
        var p1 = Guid.NewGuid();
        var p2 = Guid.NewGuid();
        var p3 = Guid.NewGuid();
        var p4 = Guid.NewGuid();
        var prompts = new List<WhoWouldPrompt>
        {
            new(Guid.NewGuid(), "Q1", "C1"),
            new(Guid.NewGuid(), "Q2", "C1"),
            new(Guid.NewGuid(), "Q3", "C1")
        };

        var game = WhoWouldGame.Create([p1, p2, p3, p4], prompts);
        game.StartSelection();
        // فقط ۲ نفر از ۴ نفر رأی می‌دهند و به دو نفر متفاوت رأی می‌دهند
        game.SubmitSelection(p1, p3);
        game.SubmitSelection(p2, p4);

        Assert.True(game.ResolveCurrentQuestion());
        Assert.Equal(WhoWouldGame.ConsensusPredictionWwp, game.TotalWwp[p1]);
        Assert.Equal(WhoWouldGame.ConsensusPredictionWwp, game.TotalWwp[p2]);
        Assert.Equal(WhoWouldGame.SpotlightBonusWwp, game.TotalWwp[p3]);
        Assert.Equal(WhoWouldGame.SpotlightBonusWwp, game.TotalWwp[p4]);
    }

    [Fact]
    public void WhoWould_AllPlayersSelfVote_ShouldTriggerFullTiePenalty()
    {
        var players = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToList();
        var prompts = new List<WhoWouldPrompt>
        {
            new(Guid.NewGuid(), "Q1", "C1"),
            new(Guid.NewGuid(), "Q2", "C1"),
            new(Guid.NewGuid(), "Q3", "C1")
        };

        var game = WhoWouldGame.Create(players, prompts);
        game.StartSelection();
        foreach (var pid in players)
            game.SubmitSelection(pid, pid);

        Assert.True(game.ResolveCurrentQuestion());
        Assert.All(players, pid => Assert.Equal(WhoWouldGame.ConsensusPredictionWwp / 2m, game.TotalWwp[pid]));
    }

    [Fact]
    public async Task CreateRoom_UniqueCodeCollision_ShouldRetryAndSucceed()
    {
        var repo = new FlakyUniqueCodeRoomRepository(failFirstAttempts: 2);
        var notifier = new RoomServiceTests.FakeGameNotifier();
        var service = new RoomService(repo, notifier);

        var room = await service.CreateRoomAsync(Guid.NewGuid(), "Host");

        Assert.NotNull(room);
        Assert.Equal(3, repo.SaveAttempts);
        Assert.Equal(2, repo.ClearTrackingCalls);
    }

    private sealed class FlakyUniqueCodeRoomRepository : IRoomRepository
    {
        private readonly int _failFirstAttempts;
        private readonly List<Room> _rooms = [];
        public int SaveAttempts { get; private set; }
        public int ClearTrackingCalls { get; private set; }

        public FlakyUniqueCodeRoomRepository(int failFirstAttempts) => _failFirstAttempts = failFirstAttempts;

        public Task<Room?> GetByIdAsync(Guid roomId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_rooms.FirstOrDefault(r => r.Id == roomId));
        public Task<Room?> GetByIdForUpdateAsync(Guid roomId, CancellationToken cancellationToken = default) => GetByIdAsync(roomId, cancellationToken);
        public Task<Room?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
            Task.FromResult(_rooms.FirstOrDefault(r => r.Code == code));
        public Task<Room?> GetByCodeForUpdateAsync(string code, CancellationToken cancellationToken = default) => GetByCodeAsync(code, cancellationToken);
        public Task<Room?> GetActiveWaitingRoomForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default) => Task.FromResult<Room?>(null);
        public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task AddAsync(Room room, CancellationToken cancellationToken = default)
        {
            _rooms.Add(room);
            return Task.CompletedTask;
        }
        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveAttempts++;
            if (SaveAttempts <= _failFirstAttempts)
                throw new InvalidOperationException("23505: duplicate key value violates unique constraint \"IX_rooms_Code\"");
            return Task.CompletedTask;
        }
        public Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default) =>
            operation(cancellationToken);
        public Task<int> CloseOrphanedActiveRoomsAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);
        public void ClearTracking()
        {
            ClearTrackingCalls++;
            _rooms.Clear();
        }
    }
}