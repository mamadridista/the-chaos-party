using ChaosParty.Api.Hubs;
using ChaosParty.Application.Matches;
using ChaosParty.Application.Realtime;
using ChaosParty.Application.Rooms;
using Microsoft.AspNetCore.SignalR;

namespace ChaosParty.Api.Realtime;

public sealed class SignalRGameNotifier : IGameNotifier
{
    private readonly IHubContext<ChaosPartyHub> _hubContext;

    public SignalRGameNotifier(IHubContext<ChaosPartyHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task NotifyRoomUpdatedAsync(RoomDto room, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(ChaosPartyHub.RoomGroup(room.Code)).SendAsync("RoomUpdated", room, cancellationToken);

    public Task NotifyMatchStartedAsync(Guid roomId, string roomCode, Guid matchId, ActiveMiniGameType miniGame, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(ChaosPartyHub.RoomGroup(roomCode)).SendAsync("MatchStarted", new { roomId, roomCode, matchId, miniGame }, cancellationToken);

    public Task NotifyMatchUpdatedAsync(MatchOverviewDto overview, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(ChaosPartyHub.RoomGroup(overview.RoomCode)).SendAsync("MatchUpdated", overview, cancellationToken);

    public Task NotifyTimerUpdatedAsync(PhaseTimerDto timer, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(ChaosPartyHub.RoomGroup(timer.RoomCode)).SendAsync("TimerUpdated", timer, cancellationToken);

    public Task NotifyFindTheSpyStateAsync(FindTheSpyPublicStateDto state, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(ChaosPartyHub.RoomGroup(state.RoomCode)).SendAsync("FindTheSpyStateUpdated", state, cancellationToken);

    public Task NotifyFindTheSpyPrivateInfoAsync(FindTheSpyPrivateInfoDto privateInfo, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(ChaosPartyHub.PlayerGroup(privateInfo.PlayerId)).SendAsync("FindTheSpyPrivateInfo", privateInfo, cancellationToken);

    public Task NotifyFakeItStateAsync(FakeItPublicStateDto state, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(ChaosPartyHub.RoomGroup(state.RoomCode)).SendAsync("FakeItStateUpdated", state, cancellationToken);

    public Task NotifyWhoWouldStateAsync(WhoWouldPublicStateDto state, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(ChaosPartyHub.RoomGroup(state.RoomCode)).SendAsync("WhoWouldStateUpdated", state, cancellationToken);

    public Task NotifyArcadePublicStateAsync(ArcadePublicStateDto state, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(ChaosPartyHub.RoomGroup(state.RoomCode)).SendAsync("ArcadePublicStateUpdated", state, cancellationToken);

    public Task NotifyArcadePrivateStateAsync(ArcadePrivateStateDto state, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(ChaosPartyHub.PlayerGroup(state.PlayerId)).SendAsync("ArcadePrivateStateUpdated", state, cancellationToken);

    public Task NotifySocialPublicStateAsync(SocialPublicStateDto state, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(ChaosPartyHub.RoomGroup(state.RoomCode)).SendAsync("SocialPublicStateUpdated", state, cancellationToken);

    public Task NotifySocialPrivateStateAsync(SocialPrivateStateDto state, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(ChaosPartyHub.PlayerGroup(state.PlayerId)).SendAsync("SocialPrivateStateUpdated", state, cancellationToken);

    public Task NotifyRolePrivateStateAsync(PermanentRolePrivateDto state, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(ChaosPartyHub.PlayerGroup(state.PlayerId)).SendAsync("RolePrivateStateUpdated", state, cancellationToken);

    public Task NotifyGrandRevealStateAsync(GrandRevealStateDto state, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(ChaosPartyHub.RoomGroup(state.RoomCode)).SendAsync("GrandRevealUpdated", state, cancellationToken);

    public Task NotifyLiveTauntAsync(LiveTauntDto taunt, CancellationToken cancellationToken = default) =>
        _hubContext.Clients.Group(ChaosPartyHub.RoomGroup(taunt.RoomCode)).SendAsync("LiveTauntReceived", taunt, cancellationToken);

    public async Task NotifyChatMessageAsync(
        ChatMessageDto message,
        IReadOnlyCollection<Guid>? recipientPlayerIds = null,
        CancellationToken cancellationToken = default)
    {
        if (recipientPlayerIds is null || recipientPlayerIds.Count == 0)
        {
            await _hubContext.Clients
                .Group(ChaosPartyHub.RoomGroup(message.RoomCode))
                .SendAsync("ChatMessageReceived", message, cancellationToken);
            return;
        }

        foreach (var pid in recipientPlayerIds)
        {
            await _hubContext.Clients
                .Group(ChaosPartyHub.PlayerGroup(pid))
                .SendAsync("ChatMessageReceived", message, cancellationToken);
        }
    }
}
