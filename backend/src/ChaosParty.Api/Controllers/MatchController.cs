using ChaosParty.Application.Matches;
using ChaosParty.Domain.Social;
using Microsoft.AspNetCore.Mvc;

namespace ChaosParty.Api.Controllers;

[ApiController]
[Route("api/matches")]
public sealed class MatchController : AuthenticatedControllerBase
{
    private readonly MatchSessionService _matchService;

    public MatchController(MatchSessionService matchService)
    {
        _matchService = matchService;
    }

    [HttpGet("active")]
    public ActionResult<MatchReconnectSnapshotDto> GetActiveForPlayer([FromQuery] Guid? playerId)
    {
        if (!TryResolvePlayerId(playerId, out var authPlayerId, out var err)) return err!;
        var snapshot = _matchService.GetActiveMatchSnapshotForPlayer(authPlayerId);
        return snapshot is null ? NoContent() : Ok(snapshot);
    }

    [HttpGet("{matchId:guid}")]
    public ActionResult<MatchOverviewDto> GetOverview(Guid matchId)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return ExecuteSafe(() => _matchService.GetMatchOverview(matchId, authPlayerId));
    }

    [HttpPost("{matchId:guid}/next-round")]
    public async Task<ActionResult<MatchOverviewDto>> AdvanceToNextRound(Guid matchId, [FromQuery] int? expectedRound = null, CancellationToken ct = default)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.AdvanceToNextRoundAsync(matchId, authPlayerId, expectedRound, ct));
    }

    [HttpGet("{matchId:guid}/timer")]
    public ActionResult<PhaseTimerDto> GetTimer(Guid matchId)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return ExecuteSafe(() => _matchService.GetTimerState(matchId, authPlayerId));
    }

    [HttpPost("{matchId:guid}/timer/toggle")]
    public async Task<ActionResult<PhaseTimerDto>> ToggleTimer(Guid matchId, [FromBody] ToggleTimerRequest request, CancellationToken ct)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.ToggleAutoTimersAsync(matchId, request.Enabled, authPlayerId, ct));
    }

    [HttpPost("{matchId:guid}/reconnect")]
    public async Task<ActionResult<MatchReconnectSnapshotDto>> Reconnect(Guid matchId, [FromQuery] Guid? playerId, CancellationToken ct)
    {
        if (!TryResolvePlayerId(playerId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.ReconnectPlayerAsync(matchId, authPlayerId, ct));
    }

    [HttpPost("{matchId:guid}/disconnect")]
    public async Task<ActionResult<MatchOverviewDto>> Disconnect(Guid matchId, [FromQuery] Guid? playerId, [FromQuery] bool force = false, CancellationToken ct = default)
    {
        if (!TryResolvePlayerId(playerId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.MarkPlayerDisconnectedAsync(matchId, authPlayerId, force, ct));
    }

    [HttpGet("{matchId:guid}/role")]
    public ActionResult<PermanentRolePrivateDto> GetPermanentRole(Guid matchId, [FromQuery] Guid? playerId)
    {
        if (!TryResolvePlayerId(playerId, out var authPlayerId, out var err)) return err!;
        return ExecuteSafe(() => _matchService.GetPermanentRoleState(matchId, authPlayerId));
    }

    [HttpPost("{matchId:guid}/role/use")]
    public async Task<ActionResult<PermanentRolePrivateDto>> UsePermanentRolePower(Guid matchId, [FromBody] UsePermanentRoleRequest request, CancellationToken ct)
    {
        if (!TryResolvePlayerId(request.PlayerId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.UsePermanentRolePowerAsync(matchId, authPlayerId, request.TargetPlayerId, ct));
    }

    [HttpPost("{matchId:guid}/reveal/guess")]
    public async Task<ActionResult<GrandRevealStateDto>> SubmitRoleGuesses(Guid matchId, [FromBody] SubmitRoleGuessesRequest request, CancellationToken ct)
    {
        if (!TryResolvePlayerId(request.PlayerId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.SubmitRoleGuessesAsync(matchId, authPlayerId, request.Guesses, ct));
    }

    [HttpPost("{matchId:guid}/reveal/finalize")]
    public async Task<ActionResult<GrandRevealStateDto>> FinalizeGrandReveal(Guid matchId, CancellationToken ct)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.FinalizeGrandRevealAsync(matchId, authPlayerId, ct));
    }

    [HttpPost("{matchId:guid}/taunt")]
    public async Task<ActionResult<LiveTauntDto>> SendTaunt(Guid matchId, [FromBody] SendTauntRequest request, CancellationToken ct)
    {
        if (!TryResolvePlayerId(request.PlayerId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.SendTauntAsync(matchId, authPlayerId, request.Message, ct));
    }

    [HttpPost("{matchId:guid}/chat")]
    public async Task<ActionResult<ChatMessageDto>> SendChat(Guid matchId, [FromBody] SendChatRequest request, CancellationToken ct)
    {
        if (!TryResolvePlayerId(request.PlayerId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.SendChatMessageAsync(matchId, authPlayerId, request.Text, request.Channel, ct));
    }
}

public sealed record ToggleTimerRequest(bool Enabled);
public sealed record UsePermanentRoleRequest(Guid PlayerId, Guid? TargetPlayerId = null);
public sealed record SubmitRoleGuessesRequest(Guid PlayerId, Dictionary<Guid, PermanentCharacterRole> Guesses);
public sealed record SendTauntRequest(Guid PlayerId, string Message);
public sealed record SendChatRequest(Guid PlayerId, string Text, string? Channel = "room");
