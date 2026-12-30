using ChaosParty.Application.Matches;
using Microsoft.AspNetCore.Mvc;

namespace ChaosParty.Api.Controllers;

[ApiController]
[Route("api/matches/{matchId:guid}/social")]
public sealed class SocialController : AuthenticatedControllerBase
{
    private readonly MatchSessionService _matchService;

    public SocialController(MatchSessionService matchService)
    {
        _matchService = matchService;
    }

    [HttpGet("state")]
    public ActionResult GetState(Guid matchId, [FromQuery] Guid? playerId)
    {
        if (!TryResolvePlayerId(playerId, out var authPlayerId, out var err)) return err!;
        return ExecuteSafe(() =>
        {
            var (publicState, privateState) = _matchService.GetSocialStateForPlayer(matchId, authPlayerId);
            return new { publicState, privateState };
        });
    }

    [HttpPost("role/use")]
    public async Task<ActionResult<SocialPublicStateDto>> UseRole(Guid matchId, [FromBody] PlayerActionRequest request, CancellationToken ct)
    {
        if (!TryResolvePlayerId(request.PlayerId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.UseRoleAbilityAsync(matchId, authPlayerId, ct));
    }

    [HttpPost("mission/complete")]
    public async Task<ActionResult<SocialPublicStateDto>> CompleteMission(Guid matchId, [FromBody] PlayerActionRequest request, CancellationToken ct)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.CompleteMissionAsync(matchId, request.PlayerId, authPlayerId, ct));
    }

    [HttpPost("betray")]
    public async Task<ActionResult<SocialPublicStateDto>> Betray(Guid matchId, [FromBody] BetrayRequest request, CancellationToken ct)
    {
        if (!TryResolvePlayerId(request.BetrayerId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.ExecuteBetrayalAsync(matchId, authPlayerId, request.TargetId, ct));
    }

    [HttpPost("cards/use")]
    public async Task<ActionResult<SocialPublicStateDto>> UseCard(Guid matchId, [FromBody] UseCardRequest request, CancellationToken ct)
    {
        if (!TryResolvePlayerId(request.PlayerId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.UseCardAsync(matchId, authPlayerId, request.CardId, request.TargetPlayerId, ct));
    }

    [HttpPost("chaos-vote/cast")]
    public async Task<ActionResult<SocialPublicStateDto>> CastChaosVote(Guid matchId, [FromBody] CastChaosVoteRequest request, CancellationToken ct)
    {
        if (!TryResolvePlayerId(request.VoterId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.CastChaosVoteAsync(matchId, authPlayerId, request.OptionCode, ct));
    }

    [HttpPost("chaos-vote/resolve")]
    public async Task<ActionResult<SocialPublicStateDto>> ResolveChaosVote(Guid matchId, CancellationToken ct)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.ResolveChaosVoteAsync(matchId, authPlayerId, ct));
    }
}

public sealed record PlayerActionRequest(Guid PlayerId);
public sealed record BetrayRequest(Guid BetrayerId, Guid TargetId);
public sealed record UseCardRequest(Guid PlayerId, Guid CardId, Guid? TargetPlayerId = null);
public sealed record CastChaosVoteRequest(Guid VoterId, string OptionCode);
