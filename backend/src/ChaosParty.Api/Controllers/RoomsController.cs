using ChaosParty.Application.Matches;
using ChaosParty.Application.Rooms;
using ChaosParty.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace ChaosParty.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class RoomsController : AuthenticatedControllerBase
{
    private readonly RoomService _roomService;
    private readonly MatchSessionService _matchSessionService;
    private readonly ILogger<RoomsController> _logger;

    public RoomsController(
        RoomService roomService,
        MatchSessionService matchSessionService,
        ILogger<RoomsController> logger)
    {
        _roomService = roomService;
        _matchSessionService = matchSessionService;
        _logger = logger;
    }

    [HttpGet("active")]
    public async Task<ActionResult<RoomDto>> GetActiveWaitingRoom(CancellationToken cancellationToken)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        var room = await _roomService.GetActiveWaitingRoomForPlayerAsync(authPlayerId, cancellationToken);
        return room is null ? NoContent() : Ok(room);
    }

    [HttpGet("{roomId:guid}")]
    public async Task<ActionResult<RoomDto>> GetRoom(Guid roomId, CancellationToken cancellationToken)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        var room = await _roomService.GetRoomForPlayerAsync(roomId, authPlayerId, cancellationToken);
        return room is null ? NotFound(new { error = "اتاق یافت نشد یا عضو آن نیستی." }) : Ok(room);
    }

    [HttpPost]
    public async Task<ActionResult<RoomDto>> CreateRoom([FromBody] CreateRoomRequest request, CancellationToken cancellationToken)
    {
        if (!TryResolvePlayerId(request.HostPlayerId, out var authPlayerId, out var err)) return err!;
        try
        {
            var room = await _roomService.CreateRoomAsync(authPlayerId, request.HostDisplayName, cancellationToken);
            return CreatedAtAction(nameof(GetRoom), new { roomId = room.Id }, room);
        }
        catch (UnauthorizedAccessException ex) { return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message }); }
        catch (DomainException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("{code}/join")]
    public async Task<ActionResult<RoomDto>> JoinRoom(string code, [FromBody] JoinRoomRequest request, CancellationToken cancellationToken)
    {
        if (!TryResolvePlayerId(request.PlayerId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _roomService.JoinRoomAsync(code, authPlayerId, request.DisplayName, cancellationToken));
    }

    [HttpPost("{roomId:guid}/leave")]
    public async Task<ActionResult<RoomDto>> LeaveRoom(Guid roomId, CancellationToken cancellationToken)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _roomService.LeaveRoomAsync(roomId, authPlayerId, cancellationToken));
    }

    [HttpPost("{roomId:guid}/return-to-lobby")]
    public async Task<ActionResult<RoomDto>> ReturnToLobby(Guid roomId, CancellationToken cancellationToken)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _roomService.ReturnToLobbyAsync(roomId, authPlayerId, cancellationToken));
    }

    [HttpPost("{roomId:guid}/ready")]
    public async Task<ActionResult<RoomDto>> SetReady(Guid roomId, [FromBody] SetReadyRequest request, CancellationToken cancellationToken)
    {
        if (!TryResolvePlayerId(request.PlayerId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _roomService.SetReadyAsync(roomId, authPlayerId, request.IsReady, cancellationToken));
    }

    [HttpPost("{roomId:guid}/start")]
    public async Task<ActionResult<RoomDto>> StartRoom(Guid roomId, [FromBody] StartRoomRequest request, CancellationToken cancellationToken)
    {
        if (!TryResolvePlayerId(request.RequestingPlayerId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(async () =>
        {
            MatchSessionService.ValidateStartParameters(request.MiniGame, request.IsMultiRound, request.TotalRounds);
            var startedRoom = false;

            try
            {
                await _roomService.StartRoomAsync(roomId, authPlayerId, cancellationToken);
                startedRoom = true;

                await _matchSessionService.StartMatchForRoomAsync(
                    roomId, request.MiniGame, request.IsMultiRound, request.AutoTimersEnabled, request.TotalRounds, cancellationToken);
            }
            catch (Exception ex)
            {
                if (startedRoom)
                {
                    _logger.LogError(ex, "Match initialization failed for room {RoomId}; reverting room to Waiting.", roomId);
                    try
                    {
                        await _roomService.RevertStartAsync(roomId, CancellationToken.None);
                    }
                    catch (Exception revertEx)
                    {
                        _logger.LogCritical(revertEx, "Failed to revert room {RoomId} from Starting back to Waiting.", roomId);
                    }
                }
                throw;
            }

            return await _roomService.GetRoomForPlayerAsync(roomId, authPlayerId, cancellationToken)
                ?? throw new DomainException("Room not found after start.");
        });
    }
}

public sealed record CreateRoomRequest(Guid HostPlayerId, string HostDisplayName);
public sealed record JoinRoomRequest(Guid PlayerId, string DisplayName);
public sealed record SetReadyRequest(Guid PlayerId, bool IsReady);
public sealed record StartRoomRequest(
    Guid RequestingPlayerId,
    ActiveMiniGameType MiniGame = ActiveMiniGameType.FindTheSpy,
    bool IsMultiRound = true,
    bool AutoTimersEnabled = true,
    int TotalRounds = 5);