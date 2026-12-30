using ChaosParty.Application.Matches;
using ChaosParty.Domain.MiniGames.Arcade;
using Microsoft.AspNetCore.Mvc;

namespace ChaosParty.Api.Controllers;

[ApiController]
[Route("api/matches/{matchId:guid}/arcade")]
public sealed class ArcadeController : AuthenticatedControllerBase
{
    private readonly MatchSessionService _matchService;

    public ArcadeController(MatchSessionService matchService)
    {
        _matchService = matchService;
    }

    [HttpGet("state")]
    public ActionResult GetState(Guid matchId, [FromQuery] Guid? playerId)
    {
        if (!TryResolvePlayerId(playerId, out var authPlayerId, out var err)) return err!;
        return ExecuteSafe(() =>
        {
            var (publicState, privateState) = _matchService.GetArcadeStateForPlayer(matchId, authPlayerId);
            return new { publicState, privateState };
        });
    }

    [HttpPost("action")]
    public async Task<ActionResult<ArcadePublicStateDto>> SubmitAction(Guid matchId, [FromBody] ArcadeActionRequest request, CancellationToken ct)
    {
        if (!TryResolvePlayerId(request.PlayerId, out var authPlayerId, out var err)) return err!;
        var input = new ArcadeActionInput(authPlayerId, request.ActionType ?? "SUBMIT", request.Choice, request.TargetPlayerId, request.Text, request.Amount, request.SplitMap);
        return await ExecuteSafeAsync(() => _matchService.SubmitArcadeActionAsync(matchId, input, ct));
    }

    [HttpPost("advance")]
    public async Task<ActionResult<ArcadePublicStateDto>> Advance(Guid matchId, [FromQuery] string? expectedPhase = null, CancellationToken ct = default)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.AdvanceArcadeAsync(matchId, authPlayerId, expectedPhase, ct));
    }
}

public sealed record ArcadeActionRequest(
    Guid PlayerId,
    string? ActionType = "SUBMIT",
    string? Choice = null,
    Guid? TargetPlayerId = null,
    string? Text = null,
    int? Amount = null,
    Dictionary<Guid, int>? SplitMap = null);
