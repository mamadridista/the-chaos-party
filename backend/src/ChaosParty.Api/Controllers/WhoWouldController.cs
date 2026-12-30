using ChaosParty.Application.Matches;
using Microsoft.AspNetCore.Mvc;

namespace ChaosParty.Api.Controllers;

[ApiController]
[Route("api/matches/{matchId:guid}/who-would")]
public sealed class WhoWouldController : AuthenticatedControllerBase
{
    private readonly MatchSessionService _matchService;

    public WhoWouldController(MatchSessionService matchService)
    {
        _matchService = matchService;
    }

    [HttpGet("state")]
    public ActionResult<WhoWouldPublicStateDto> GetState(Guid matchId)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return ExecuteSafe(() => _matchService.GetWhoWouldState(matchId, authPlayerId));
    }

    [HttpPost("start-selection")]
    public async Task<ActionResult<WhoWouldPublicStateDto>> StartSelection(Guid matchId, [FromQuery] string? expectedPhase = null, CancellationToken ct = default)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.StartWhoWouldSelectionAsync(matchId, authPlayerId, expectedPhase, ct));
    }

    [HttpPost("select")]
    public async Task<ActionResult<WhoWouldPublicStateDto>> SubmitSelection(Guid matchId, [FromBody] WhoWouldSelectRequest request, CancellationToken ct)
    {
        if (!TryResolvePlayerId(request.VoterId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.SubmitWhoWouldSelectionAsync(matchId, authPlayerId, request.TargetPlayerId, ct));
    }

    [HttpPost("resolve-question")]
    public async Task<ActionResult<WhoWouldPublicStateDto>> ResolveQuestion(Guid matchId, [FromQuery] string? expectedPhase = null, CancellationToken ct = default)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.ResolveWhoWouldQuestionAsync(matchId, authPlayerId, expectedPhase, ct));
    }

    [HttpPost("next")]
    public async Task<ActionResult<WhoWouldPublicStateDto>> Next(Guid matchId, [FromQuery] string? expectedPhase = null, CancellationToken ct = default)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.AdvanceWhoWouldAsync(matchId, authPlayerId, expectedPhase, ct));
    }
}

public sealed record WhoWouldSelectRequest(Guid VoterId, Guid TargetPlayerId);
