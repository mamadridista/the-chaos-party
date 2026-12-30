using ChaosParty.Api.Security;
using ChaosParty.Application.Matches;
using ChaosParty.Application.Rooms;
using ChaosParty.Application.Security;
using Microsoft.AspNetCore.SignalR;

namespace ChaosParty.Api.Hubs;

public sealed class ChaosPartyHub : Hub
{
    private readonly PlayerAuthService _authService;
    private readonly RoomService _roomService;
    private readonly MatchSessionStore _sessionStore;
    private readonly MatchSessionService _matchService;
    private readonly HubConnectionTracker _tracker;
    private readonly ILogger<ChaosPartyHub> _logger;

    public ChaosPartyHub(
        PlayerAuthService authService,
        RoomService roomService,
        MatchSessionStore sessionStore,
        MatchSessionService matchService,
        HubConnectionTracker tracker,
        ILogger<ChaosPartyHub> logger)
    {
        _authService = authService;
        _roomService = roomService;
        _sessionStore = sessionStore;
        _matchService = matchService;
        _tracker = tracker;
        _logger = logger;
    }

    public static string RoomGroup(string roomCode) => $"room:{roomCode.Trim().ToUpperInvariant()}";
    public static string PlayerGroup(Guid playerId) => $"player:{playerId}";

    public async Task JoinRoomChannel(string roomCode, Guid playerId)
    {
        var authPlayerId = ResolveHubPlayerId()
            ?? throw new HubException("Unauthorized: valid session token is required.");

        if (playerId != Guid.Empty && playerId != authPlayerId)
            throw new HubException("Forbidden: player identity mismatch.");

        if (string.IsNullOrWhiteSpace(roomCode))
            throw new HubException("Invalid room code.");

        var normalizedCode = roomCode.Trim().ToUpperInvariant();
        var isMember = _sessionStore.IsPlayerMemberOfRoomCode(normalizedCode, authPlayerId) ||
                       await _roomService.IsPlayerMemberOfRoomCodeAsync(normalizedCode, authPlayerId);
        if (!isMember)
            throw new HubException("Forbidden: player is not a member of this room.");

        _tracker.Register(Context.ConnectionId, authPlayerId, normalizedCode);
        await Groups.AddToGroupAsync(Context.ConnectionId, RoomGroup(normalizedCode));
        await Groups.AddToGroupAsync(Context.ConnectionId, PlayerGroup(authPlayerId));

        try
        {
            await _matchService.CancelPendingDisconnectByRoomCodeAsync(normalizedCode, authPlayerId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to cancel pending disconnect for player {PlayerId} in room {RoomCode}.", authPlayerId, normalizedCode);
        }
    }

    public async Task LeaveRoomChannel(string roomCode, Guid playerId)
    {
        var authPlayerId = ResolveHubPlayerId()
            ?? throw new HubException("Unauthorized: valid session token is required.");

        if (playerId != Guid.Empty && playerId != authPlayerId)
            throw new HubException("Forbidden: player identity mismatch.");

        if (string.IsNullOrWhiteSpace(roomCode))
            throw new HubException("Invalid room code.");

        var normalizedCode = roomCode.Trim().ToUpperInvariant();
        var result = _tracker.UnregisterFromRoom(Context.ConnectionId, normalizedCode);

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, RoomGroup(normalizedCode));

        // Only remove PlayerGroup if this connection no longer belongs to any room
        if (result is null || !result.ConnectionHasRemainingRooms)
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, PlayerGroup(authPlayerId));

        if (result is not null && !result.PlayerHasRemainingConnectionsInRoom)
            await DisconnectFromRoomMatchSafeAsync(normalizedCode, authPlayerId);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var disconnect = _tracker.UnregisterConnection(Context.ConnectionId);
        if (disconnect is not null)
        {
            foreach (var roomCode in disconnect.RoomsWithNoRemainingPlayerConnections)
            {
                await DisconnectFromRoomMatchSafeAsync(roomCode, disconnect.PlayerId);
            }
        }

        if (exception is not null)
            _logger.LogDebug(exception, "SignalR connection {ConnectionId} disconnected with error.", Context.ConnectionId);

        await base.OnDisconnectedAsync(exception);
    }

    private async Task DisconnectFromRoomMatchSafeAsync(string roomCode, Guid playerId)
    {
        try
        {
            await _matchService.MarkPlayerDisconnectedByRoomCodeAsync(roomCode, playerId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to mark player {PlayerId} disconnected in room {RoomCode}.", playerId, roomCode);
        }
    }

    private Guid? ResolveHubPlayerId()
    {
        var httpContext = Context.GetHttpContext();
        if (httpContext is null) return null;
        var fromItems = httpContext.GetAuthenticatedPlayerId();
        if (fromItems.HasValue) return fromItems;
        var token = PlayerTokenMiddleware.ExtractToken(httpContext.Request);
        return _authService.ValidateToken(token)?.PlayerId;
    }
}