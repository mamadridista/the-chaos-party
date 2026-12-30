using ChaosParty.Application.Matches;
using ChaosParty.Application.Rooms;
using ChaosParty.Application.Security;
using ChaosParty.Domain.Enums;
using ChaosParty.Domain.Exceptions;
using ChaosParty.Domain.MiniGames.Arcade;

namespace ChaosParty.Application.Tests;

public class BugReportRegressionTests
{
    private static async Task<(MatchSessionService Service, MatchSessionStore Store, RoomDto Room, List<Guid> Players)> SetupMatchAsync(
        ActiveMiniGameType game = ActiveMiniGameType.SplitOrSteal,
        bool isMultiRound = false,
        int totalRounds = 4)
    {
        var repo = new RoomServiceTests.InMemoryRoomRepository();
        var notifier = new RoomServiceTests.FakeGameNotifier();
        var roomService = new RoomService(repo, notifier);
        var store = new MatchSessionStore();
        var content = GameContentProvider.CreateDefault();
        var matchService = new MatchSessionService(repo, store, notifier, content);

        var p1 = Guid.NewGuid();
        var room = await roomService.CreateRoomAsync(p1, "Host");
        await roomService.SetReadyAsync(room.Id, p1, true);
        var players = new List<Guid> { p1 };

        for (var i = 2; i <= 4; i++)
        {
            var pid = Guid.NewGuid();
            players.Add(pid);
            await roomService.JoinRoomAsync(room.Code, pid, $"P{i}");
            await roomService.SetReadyAsync(room.Id, pid, true);
        }

        await roomService.StartRoomAsync(room.Id, p1);
        await matchService.StartMatchForRoomAsync(room.Id, game, isMultiRound, true, totalRounds);
        return (matchService, store, room, players);
    }

    [Fact]
    public async Task Bug01_MexicanStandoff_InvalidTargetShouldThrowAndNotCorruptMatch()
    {
        var (svc, store, _, players) = await SetupMatchAsync(ActiveMiniGameType.MexicanStandoff, false);
        var matchId = store.GetAll().Single().MatchId;

        await Assert.ThrowsAsync<DomainException>(() =>
            svc.SubmitArcadeActionAsync(matchId, new ArcadeActionInput(players[0], "SUBMIT", Choice: "SHOOT", TargetPlayerId: Guid.NewGuid())));

        // Match remains completely healthy
        var pub = await svc.SubmitArcadeActionAsync(matchId, new ArcadeActionInput(players[0], "SUBMIT", Choice: "SHIELD"));
        Assert.NotNull(pub);
    }

    [Fact]
    public async Task Bug02_PiratesSplit_IntegerOverflowShouldBeRejected()
    {
        var (svc, store, _, players) = await SetupMatchAsync(ActiveMiniGameType.PiratesSplit, false);
        var matchId = store.GetAll().Single().MatchId;
        var (pub, _) = svc.GetArcadeStateForPlayer(matchId, players[0]);
        var captainId = pub.State.ActiveActorIds[0];

        var overflowSplit = new Dictionary<Guid, int>
        {
            [players[0]] = int.MaxValue,
            [players[1]] = int.MaxValue,
            [players[2]] = 102,
            [players[3]] = 0
        };

        await Assert.ThrowsAsync<DomainException>(() =>
            svc.SubmitArcadeActionAsync(matchId, new ArcadeActionInput(captainId, "SUBMIT", SplitMap: overflowSplit)));
    }

    [Fact]
    public void Bug03_PlayerAuthService_SignedTokenRejectsTampering()
    {
        var auth = new PlayerAuthService("unit-test-super-secret-signing-key", null);
        var session = auth.IssueGuestSession(null, "Mamad");
        var valid = auth.ValidateToken(session.Token);
        Assert.NotNull(valid);
        Assert.Equal(session.PlayerId, valid!.PlayerId);

        var tampered = session.Token[..^2] + (session.Token.EndsWith("AA") ? "BB" : "AA");
        Assert.Null(auth.ValidateToken(tampered));
    }

    [Fact]
    public async Task Bug04_HostOnlyAdvance_ShouldThrowUnauthorizedForNonHost()
    {
        var (svc, store, _, players) = await SetupMatchAsync(ActiveMiniGameType.SplitOrSteal, false);
        var matchId = store.GetAll().Single().MatchId;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.AdvanceArcadeAsync(matchId, requestingPlayerId: players[1]));
    }

    [Fact]
    public async Task Bug05_SingleRoundMatch_ShouldCompleteAndNotRemainActive()
    {
        var (svc, store, _, players) = await SetupMatchAsync(ActiveMiniGameType.SplitOrSteal, isMultiRound: false);
        var matchId = store.GetAll().Single().MatchId;

        var safety = 0;
        while (svc.GetMatchOverview(matchId).Status != MatchStatus.Completed && safety++ < 15)
        {
            await svc.AdvanceArcadeAsync(matchId, requestingPlayerId: players[0]);
        }

        Assert.Equal(MatchStatus.Completed, svc.GetMatchOverview(matchId).Status);
        Assert.Null(svc.GetActiveMatchSnapshotForPlayer(players[0]));
    }

    [Fact]
    public async Task Bug06_DoubleAdvanceWithStaleExpectedPhase_ShouldBeRejected()
    {
        var (svc, store, _, players) = await SetupMatchAsync(ActiveMiniGameType.SplitOrSteal, false);
        var matchId = store.GetAll().Single().MatchId;
        var (pub, _) = svc.GetArcadeStateForPlayer(matchId, players[0]);
        var phaseKey = $"{pub.State.SubRound}:{pub.State.PhaseCode}";

        await svc.AdvanceArcadeAsync(matchId, players[0], expectedPhase: phaseKey);
        await Assert.ThrowsAsync<DomainException>(() =>
            svc.AdvanceArcadeAsync(matchId, players[0], expectedPhase: phaseKey));
    }

    [Fact]
    public async Task Bug10_PausedMatch_ShouldRejectActionsAndAdvance()
    {
        var (svc, store, _, players) = await SetupMatchAsync(ActiveMiniGameType.SplitOrSteal, false);
        var matchId = store.GetAll().Single().MatchId;

        await svc.MarkPlayerDisconnectedAsync(matchId, players[1], force: true);
        await svc.MarkPlayerDisconnectedAsync(matchId, players[2], force: true);
        await svc.MarkPlayerDisconnectedAsync(matchId, players[3], force: true);

        Assert.Equal(MatchStatus.Paused, svc.GetMatchOverview(matchId).Status);

        await Assert.ThrowsAsync<DomainException>(() =>
            svc.AdvanceArcadeAsync(matchId, players[0]));
        await Assert.ThrowsAsync<DomainException>(() =>
            svc.SubmitArcadeActionAsync(matchId, new ArcadeActionInput(players[0], "SUBMIT", Choice: "SPLIT")));
    }

    [Fact]
    public void Bug11_InvalidMiniGameParameter_ShouldThrowBeforeStarting()
    {
        Assert.Throws<DomainException>(() =>
            MatchSessionService.ValidateStartParameters((ActiveMiniGameType)999, isMultiRound: false, totalRounds: 1));
    }

    [Fact]
    public async Task Bug13_HotPotatoHeatMeter_ShouldNotRevealExactFuseLength()
    {
        var (svc, store, _, players) = await SetupMatchAsync(ActiveMiniGameType.HotPotato, false);
        var matchId = store.GetAll().Single().MatchId;
        var (pub0, _) = svc.GetArcadeStateForPlayer(matchId, players[0]);
        Assert.Equal(12, pub0.State.MeterValue);
    }

    [Fact]
    public async Task Bug23_TauntWhileChatLocked_ShouldBeRejected()
    {
        var (svc, store, _, players) = await SetupMatchAsync(ActiveMiniGameType.FakeIt, false);
        var matchId = store.GetAll().Single().MatchId;
        await Assert.ThrowsAsync<DomainException>(() =>
            svc.SendTauntAsync(matchId, players[0], "سلام!"));
    }
}
