using ChaosParty.Application.Matches;
using ChaosParty.Application.Realtime;
using ChaosParty.Application.Rooms;
using ChaosParty.Domain.Enums;
using ChaosParty.Domain.Exceptions;

namespace ChaosParty.Application.Tests;

public class AuditReportCpRegressionTests
{
    private static async Task<(RoomService RoomService, RoomServiceTests.InMemoryRoomRepository Repo, RoomDto Room, Guid HostId)> CreateReadyRoomAsync(
        IGameNotifier notifier)
    {
        var repo = new RoomServiceTests.InMemoryRoomRepository();
        var roomService = new RoomService(repo, notifier);

        var hostId = Guid.NewGuid();
        var room = await roomService.CreateRoomAsync(hostId, "Host");
        await roomService.SetReadyAsync(room.Id, hostId, true);

        for (var i = 2; i <= 4; i++)
        {
            var pid = Guid.NewGuid();
            await roomService.JoinRoomAsync(room.Code, pid, $"P{i}");
            await roomService.SetReadyAsync(room.Id, pid, true);
        }

        return (roomService, repo, room, hostId);
    }

    [Fact]
    public async Task Cp01_StartRoom_WhenRoomUpdatedSignalRFails_ShouldStillSucceedAndTransitionToStarting()
    {
        var notifier = new FaultyGameNotifier();
        var (roomService, repo, room, hostId) = await CreateReadyRoomAsync(notifier);

        notifier.ThrowOnRoomUpdated = true;

        var started = await roomService.StartRoomAsync(room.Id, hostId);

        Assert.Equal(RoomStatus.Starting, started.Status);
        var entity = await repo.GetByIdAsync(room.Id);
        Assert.NotNull(entity);
        Assert.Equal(RoomStatus.Starting, entity!.Status);
    }

    [Fact]
    public async Task Cp01_StartMatch_WhenMatchStartedSignalRFails_ShouldKeepCommittedMatchAndInProgressRoom()
    {
        var notifier = new FaultyGameNotifier();
        var (roomService, repo, room, hostId) = await CreateReadyRoomAsync(notifier);
        var store = new MatchSessionStore();
        var matchService = new MatchSessionService(repo, store, notifier, GameContentProvider.CreateDefault());

        await roomService.StartRoomAsync(room.Id, hostId);
        notifier.ThrowOnMatchStarted = true;

        await matchService.StartMatchForRoomAsync(
            room.Id,
            ActiveMiniGameType.SplitOrSteal,
            isMultiRound: false,
            autoTimersEnabled: true,
            totalRounds: 1);

        var entity = await repo.GetByIdAsync(room.Id);
        Assert.NotNull(entity);
        Assert.Equal(RoomStatus.InProgress, entity!.Status);
        Assert.Single(store.GetAll());
    }

    [Fact]
    public async Task Cp01_StartRoom_ConcurrentHostRequests_ShouldAllowOnlyOneStart()
    {
        var notifier = new FaultyGameNotifier();
        var (roomService, _, room, hostId) = await CreateReadyRoomAsync(notifier);

        var tasks = Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
        {
            try
            {
                await roomService.StartRoomAsync(room.Id, hostId);
                return true;
            }
            catch (DomainException)
            {
                return false;
            }
        })).ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.Equal(1, results.Count(ok => ok));
        Assert.Equal(1, results.Count(ok => !ok));
    }

    [Fact]
    public void Cp05_GameContentProvider_DuplicateFakeItPromptId_ShouldFallbackWithWarning()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"chaos-cp05-dup-{Guid.NewGuid():N}.json");
        try
        {
            var dupId = Guid.NewGuid();
            var json = $$"""
            {
              "spyWords": [{ "word": "پیتزا", "category": "غذا" }],
              "fakeItPrompts": [
                { "promptId": "{{dupId}}", "questionText": "Q1", "correctAnswer": "A1", "category": "C1" },
                { "promptId": "{{dupId}}", "questionText": "Q2", "correctAnswer": "A2", "category": "C1" },
                { "promptId": "{{Guid.NewGuid()}}", "questionText": "Q3", "correctAnswer": "A3", "category": "C1" }
              ],
              "whoWouldPrompts": [
                { "promptId": "{{Guid.NewGuid()}}", "questionText": "W1", "category": "C1" },
                { "promptId": "{{Guid.NewGuid()}}", "questionText": "W2", "category": "C1" },
                { "promptId": "{{Guid.NewGuid()}}", "questionText": "W3", "category": "C1" }
              ],
              "missions": [
                { "code": "M1", "type": "Public", "title": "T1" },
                { "code": "M2", "type": "Social", "title": "T2" },
                { "code": "M3", "type": "Secret", "title": "T3" },
                { "code": "M4", "type": "Secret", "title": "T4" }
              ],
              "chaosVoteOptions": [
                { "code": "CARD_DROP", "label": "L1" },
                { "code": "CHAOS_BONUS", "label": "L2" }
              ]
            }
            """;
            File.WriteAllText(tempFile, json);

            var provider = GameContentProvider.LoadFromPaths(tempFile);

            Assert.False(provider.LoadedFromFile);
            Assert.Contains("duplicate PromptId", provider.LoadWarning ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void Cp05_GameContentProvider_NullEntryInSpyWords_ShouldFallbackWithWarning()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"chaos-cp05-null-{Guid.NewGuid():N}.json");
        try
        {
            var json = $$"""
            {
              "spyWords": [null],
              "fakeItPrompts": [
                { "promptId": "{{Guid.NewGuid()}}", "questionText": "Q1", "correctAnswer": "A1", "category": "C1" },
                { "promptId": "{{Guid.NewGuid()}}", "questionText": "Q2", "correctAnswer": "A2", "category": "C1" },
                { "promptId": "{{Guid.NewGuid()}}", "questionText": "Q3", "correctAnswer": "A3", "category": "C1" }
              ],
              "whoWouldPrompts": [
                { "promptId": "{{Guid.NewGuid()}}", "questionText": "W1", "category": "C1" },
                { "promptId": "{{Guid.NewGuid()}}", "questionText": "W2", "category": "C1" },
                { "promptId": "{{Guid.NewGuid()}}", "questionText": "W3", "category": "C1" }
              ],
              "missions": [
                { "code": "M1", "type": "Public", "title": "T1" },
                { "code": "M2", "type": "Social", "title": "T2" },
                { "code": "M3", "type": "Secret", "title": "T3" },
                { "code": "M4", "type": "Secret", "title": "T4" }
              ],
              "chaosVoteOptions": [
                { "code": "CARD_DROP", "label": "L1" },
                { "code": "CHAOS_BONUS", "label": "L2" }
              ]
            }
            """;
            File.WriteAllText(tempFile, json);

            var provider = GameContentProvider.LoadFromPaths(tempFile);

            Assert.False(provider.LoadedFromFile);
            Assert.Contains("SpyWords[0]", provider.LoadWarning ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void Cp05_GameContentProvider_InvalidMissionEnum_ShouldFallbackWithWarning()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"chaos-cp05-enum-{Guid.NewGuid():N}.json");
        try
        {
            var json = $$"""
            {
              "spyWords": [{ "word": "پیتزا", "category": "غذا" }],
              "fakeItPrompts": [
                { "promptId": "{{Guid.NewGuid()}}", "questionText": "Q1", "correctAnswer": "A1", "category": "C1" },
                { "promptId": "{{Guid.NewGuid()}}", "questionText": "Q2", "correctAnswer": "A2", "category": "C1" },
                { "promptId": "{{Guid.NewGuid()}}", "questionText": "Q3", "correctAnswer": "A3", "category": "C1" }
              ],
              "whoWouldPrompts": [
                { "promptId": "{{Guid.NewGuid()}}", "questionText": "W1", "category": "C1" },
                { "promptId": "{{Guid.NewGuid()}}", "questionText": "W2", "category": "C1" },
                { "promptId": "{{Guid.NewGuid()}}", "questionText": "W3", "category": "C1" }
              ],
              "missions": [
                { "code": "M1", "type": 999, "title": "T1" },
                { "code": "M2", "type": "Social", "title": "T2" },
                { "code": "M3", "type": "Secret", "title": "T3" },
                { "code": "M4", "type": "Secret", "title": "T4" }
              ],
              "chaosVoteOptions": [
                { "code": "CARD_DROP", "label": "L1" },
                { "code": "CHAOS_BONUS", "label": "L2" }
              ]
            }
            """;
            File.WriteAllText(tempFile, json);

            var provider = GameContentProvider.LoadFromPaths(tempFile);

            Assert.False(provider.LoadedFromFile);
            Assert.Contains("MissionType", provider.LoadWarning ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void Cp06_ValidateStartParameters_InvalidMiniGameInMultiRoundMode_ShouldThrow()
    {
        Assert.Throws<DomainException>(() =>
            MatchSessionService.ValidateStartParameters((ActiveMiniGameType)999, isMultiRound: true, totalRounds: 5));
    }

    private sealed class FaultyGameNotifier : IGameNotifier
    {
        public bool ThrowOnRoomUpdated { get; set; }
        public bool ThrowOnMatchStarted { get; set; }

        public Task NotifyRoomUpdatedAsync(RoomDto room, CancellationToken cancellationToken = default) =>
            ThrowOnRoomUpdated
                ? Task.FromException(new InvalidOperationException("Simulated SignalR RoomUpdated failure."))
                : Task.CompletedTask;

        public Task NotifyMatchStartedAsync(Guid roomId, string roomCode, Guid matchId, ActiveMiniGameType miniGame, CancellationToken cancellationToken = default) =>
            ThrowOnMatchStarted
                ? Task.FromException(new InvalidOperationException("Simulated SignalR MatchStarted failure."))
                : Task.CompletedTask;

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