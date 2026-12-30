using ChaosParty.Application.Matches;
using Microsoft.AspNetCore.Mvc;

namespace ChaosParty.Api.Controllers;

[ApiController]
[Route("api/matches/{matchId:guid}/find-the-spy")]
public sealed class FindTheSpyController : AuthenticatedControllerBase
{
    private readonly MatchSessionService _matchService;

    public FindTheSpyController(MatchSessionService matchService)
    {
        _matchService = matchService;
    }

    [HttpGet("state")]
    public ActionResult GetState(Guid matchId, [FromQuery] Guid? playerId)
    {
        if (!TryResolvePlayerId(playerId, out var authPlayerId, out var err)) return err!;
        return ExecuteSafe(() =>
        {
            var (publicState, privateInfo) = _matchService.GetStateForPlayer(matchId, authPlayerId);
            return new { publicState, privateInfo };
        });
    }

    [HttpPost("start-clues")]
    public async Task<ActionResult<FindTheSpyPublicStateDto>> StartClues(Guid matchId, [FromQuery] string? expectedPhase = null, CancellationToken ct = default)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.StartCluesAsync(matchId, authPlayerId, expectedPhase, ct));
    }

    [HttpPost("clues")]
    public async Task<ActionResult<FindTheSpyPublicStateDto>> SubmitClue(Guid matchId, [FromBody] SubmitClueRequest request, CancellationToken ct)
    {
        if (!TryResolvePlayerId(request.PlayerId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.SubmitClueAsync(matchId, authPlayerId, request.ClueText, ct));
    }

    [HttpPost("vote")]
    public async Task<ActionResult<FindTheSpyPublicStateDto>> CastVote(Guid matchId, [FromBody] CastVoteRequest request, CancellationToken ct)
    {
        if (!TryResolvePlayerId(request.VoterId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.CastVoteAsync(matchId, authPlayerId, request.TargetPlayerId, ct));
    }

    [HttpPost("prepare-vote")]
    public async Task<ActionResult<FindTheSpyPublicStateDto>> PrepareVote(Guid matchId, [FromQuery] string? expectedPhase = null, CancellationToken ct = default)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.EnterVotePreparationAsync(matchId, authPlayerId, expectedPhase, ct));
    }

    [HttpPost("resolve-vote")]
    public async Task<ActionResult<FindTheSpyPublicStateDto>> ResolveVote(Guid matchId, [FromQuery] string? expectedPhase = null, CancellationToken ct = default)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.ResolveVotingAsync(matchId, authPlayerId, expectedPhase, ct));
    }

    [HttpPost("spy-guess")]
    public async Task<ActionResult<FindTheSpyPublicStateDto>> SubmitSpyGuess(Guid matchId, [FromBody] SpyGuessRequest request, CancellationToken ct)
    {
        if (!TryResolvePlayerId(request.PlayerId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.SubmitSpyGuessAsync(matchId, authPlayerId, request.Guess, ct));
    }
}

public sealed record SubmitClueRequest(Guid PlayerId, string ClueText);
public sealed record CastVoteRequest(Guid VoterId, Guid TargetPlayerId);
public sealed record SpyGuessRequest(Guid PlayerId, string Guess);
