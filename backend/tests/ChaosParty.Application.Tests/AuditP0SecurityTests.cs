using ChaosParty.Domain.Social;
using ChaosParty.Application.Matches;
using ChaosParty.Application.Realtime;
using ChaosParty.Application.Rooms;
using ChaosParty.Domain.Enums;

namespace ChaosParty.Application.Tests;

public class AuditP0SecurityTests
{
    private static async Task<(MatchSessionService MatchService, CapturingGameNotifier Notifier, Guid RoomId, List<Guid> PlayerIds)>
        CreateStartedRoomAsync()
    {
        var repo = new RoomServiceTests.InMemoryRoomRepository();
        var notifier = new CapturingGameNotifier();
        var roomService = new RoomService(repo, notifier);
        var store = new MatchSessionStore();
        var matchService = new MatchSessionService(repo, store, notifier, GameContentProvider.CreateDefault());

        var players = new List<Guid>();
        var hostId = Guid.NewGuid();
        players.Add(hostId);

        var room = await roomService.CreateRoomAsync(hostId, "Host");
        await roomService.SetReadyAsync(room.Id, hostId, true);

        for (var i = 2; i <= 4; i++)
        {
            var pid = Guid.NewGuid();
            players.Add(pid);
            await roomService.JoinRoomAsync(room.Code, pid, $"P{i}");
            await roomService.SetReadyAsync(room.Id, pid, true);
        }

        await roomService.StartRoomAsync(room.Id, hostId);
        return (matchService, notifier, room.Id, players);
    }

    [Fact]
    public async Task FindTheSpy_PublicBroadcast_ShouldNeverLeakSpyOrSecretWordDuringActiveGame()
    {
        var (matchService, notifier, roomId, players) = await CreateStartedRoomAsync();

        await matchService.StartMatchForRoomAsync(
            roomId,
            ActiveMiniGameType.FindTheSpy,
            isMultiRound: false,
            autoTimersEnabled: true,
            totalRounds: 1);

        Assert.NotEmpty(notifier.FindTheSpyPublicStates);
        foreach (var pub in notifier.FindTheSpyPublicStates)
        {
            Assert.Null(pub.RevealedSpyPlayerId);
            Assert.Null(pub.RevealedSecretWord);
        }

        Assert.Equal(players.Count, notifier.FindTheSpyPrivateInfos.Count);
        var spyInfos = notifier.FindTheSpyPrivateInfos.Where(i => i.IsSpy).ToList();
        var citizenInfos = notifier.FindTheSpyPrivateInfos.Where(i => !i.IsSpy).ToList();

        Assert.Single(spyInfos);
        Assert.Null(spyInfos[0].SecretWord);
        Assert.Equal(players.Count - 1, citizenInfos.Count);
        Assert.All(citizenInfos, info => Assert.False(string.IsNullOrWhiteSpace(info.SecretWord)));
    }

    [Fact]
    public async Task MultiRoundMatch_PublicOverview_ShouldNotLeakHiddenRolesBeforeGrandReveal()
    {
        var (matchService, notifier, roomId, players) = await CreateStartedRoomAsync();

        await matchService.StartMatchForRoomAsync(
            roomId,
            ActiveMiniGameType.SplitOrSteal,
            isMultiRound: true,
            autoTimersEnabled: true,
            totalRounds: 4);

        Assert.NotEmpty(notifier.MatchOverviews);
        foreach (var overview in notifier.MatchOverviews)
        {
            Assert.Equal(GrandRevealPhase.NotStarted, overview.GrandRevealPhase);
            Assert.All(overview.Leaderboard, row => Assert.Null(row.RevealedCharacterKey));
        }

        // هر بازیکن باید فقط نقش خصوصی خودش را دریافت کرده باشد
        var uniqueRecipients = notifier.RolePrivateStates.Select(r => r.PlayerId).Distinct().ToList();
        Assert.Equal(players.Count, uniqueRecipients.Count);
        Assert.All(players, pid => Assert.Contains(pid, uniqueRecipients));
    }

    private sealed class CapturingGameNotifier : IGameNotifier
    {
        public List<MatchOverviewDto> MatchOverviews { get; } = [];
        public List<FindTheSpyPublicStateDto> FindTheSpyPublicStates { get; } = [];
        public List<FindTheSpyPrivateInfoDto> FindTheSpyPrivateInfos { get; } = [];
        public List<PermanentRolePrivateDto> RolePrivateStates { get; } = [];

        public Task NotifyRoomUpdatedAsync(RoomDto room, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyMatchStartedAsync(Guid roomId, string roomCode, Guid matchId, ActiveMiniGameType miniGame, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task NotifyMatchUpdatedAsync(MatchOverviewDto overview, CancellationToken cancellationToken = default)
        {
            MatchOverviews.Add(overview);
            return Task.CompletedTask;
        }

        public Task NotifyTimerUpdatedAsync(PhaseTimerDto timer, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task NotifyFindTheSpyStateAsync(FindTheSpyPublicStateDto state, CancellationToken cancellationToken = default)
        {
            FindTheSpyPublicStates.Add(state);
            return Task.CompletedTask;
        }

        public Task NotifyFindTheSpyPrivateInfoAsync(FindTheSpyPrivateInfoDto privateInfo, CancellationToken cancellationToken = default)
        {
            FindTheSpyPrivateInfos.Add(privateInfo);
            return Task.CompletedTask;
        }

        public Task NotifyFakeItStateAsync(FakeItPublicStateDto state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyWhoWouldStateAsync(WhoWouldPublicStateDto state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyArcadePublicStateAsync(ArcadePublicStateDto state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyArcadePrivateStateAsync(ArcadePrivateStateDto state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifySocialPublicStateAsync(SocialPublicStateDto state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifySocialPrivateStateAsync(SocialPrivateStateDto state, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task NotifyRolePrivateStateAsync(PermanentRolePrivateDto state, CancellationToken cancellationToken = default)
        {
            RolePrivateStates.Add(state);
            return Task.CompletedTask;
        }

        public Task NotifyGrandRevealStateAsync(GrandRevealStateDto state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyLiveTauntAsync(LiveTauntDto taunt, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task NotifyChatMessageAsync(ChatMessageDto message, IReadOnlyCollection<Guid>? recipientPlayerIds = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}