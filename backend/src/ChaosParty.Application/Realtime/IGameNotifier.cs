using ChaosParty.Application.Matches;
using ChaosParty.Application.Rooms;

namespace ChaosParty.Application.Realtime;

public interface IGameNotifier
{
    Task NotifyRoomUpdatedAsync(RoomDto room, CancellationToken cancellationToken = default);
    Task NotifyMatchStartedAsync(Guid roomId, string roomCode, Guid matchId, ActiveMiniGameType miniGame, CancellationToken cancellationToken = default);
    Task NotifyMatchUpdatedAsync(MatchOverviewDto overview, CancellationToken cancellationToken = default);
    Task NotifyTimerUpdatedAsync(PhaseTimerDto timer, CancellationToken cancellationToken = default);
    Task NotifyFindTheSpyStateAsync(FindTheSpyPublicStateDto state, CancellationToken cancellationToken = default);
    Task NotifyFindTheSpyPrivateInfoAsync(FindTheSpyPrivateInfoDto privateInfo, CancellationToken cancellationToken = default);
    Task NotifyFakeItStateAsync(FakeItPublicStateDto state, CancellationToken cancellationToken = default);
    Task NotifyWhoWouldStateAsync(WhoWouldPublicStateDto state, CancellationToken cancellationToken = default);
    Task NotifyArcadePublicStateAsync(ArcadePublicStateDto state, CancellationToken cancellationToken = default);
    Task NotifyArcadePrivateStateAsync(ArcadePrivateStateDto state, CancellationToken cancellationToken = default);
    Task NotifySocialPublicStateAsync(SocialPublicStateDto state, CancellationToken cancellationToken = default);
    Task NotifySocialPrivateStateAsync(SocialPrivateStateDto state, CancellationToken cancellationToken = default);
    Task NotifyRolePrivateStateAsync(PermanentRolePrivateDto state, CancellationToken cancellationToken = default);
    Task NotifyGrandRevealStateAsync(GrandRevealStateDto state, CancellationToken cancellationToken = default);
    Task NotifyLiveTauntAsync(LiveTauntDto taunt, CancellationToken cancellationToken = default);
    Task NotifyChatMessageAsync(ChatMessageDto message, IReadOnlyCollection<Guid>? recipientPlayerIds = null, CancellationToken cancellationToken = default);
}
