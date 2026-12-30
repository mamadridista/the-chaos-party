using ChaosParty.Application.Matches;
using Microsoft.AspNetCore.Mvc;

namespace ChaosParty.Api.Controllers;

[ApiController]
[Route("api/matches/{matchId:guid}/fake-it")]
public sealed class FakeItController : AuthenticatedControllerBase
{
    private readonly MatchSessionService _matchService;

    public FakeItController(MatchSessionService matchService)
    {
        _matchService = matchService;
    }

    [HttpGet("state")]
    public ActionResult<FakeItPublicStateDto> GetState(Guid matchId)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return ExecuteSafe(() => _matchService.GetFakeItState(matchId, authPlayerId));
    }

    [HttpPost("start-submission")]
    public async Task<ActionResult<FakeItPublicStateDto>> StartSubmission(Guid matchId, [FromQuery] string? expectedPhase = null, CancellationToken ct = default)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.StartFakeSubmissionAsync(matchId, authPlayerId, expectedPhase, ct));
    }

    [HttpPost("submit")]
    public async Task<ActionResult<FakeItPublicStateDto>> SubmitFakeAnswer(Guid matchId, [FromBody] SubmitFakeAnswerRequest request, CancellationToken ct)
    {
        if (!TryResolvePlayerId(request.PlayerId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.SubmitFakeAnswerAsync(matchId, authPlayerId, request.FakeText, ct));
    }

    [HttpPost("start-voting")]
    public async Task<ActionResult<FakeItPublicStateDto>> StartVoting(Guid matchId, [FromQuery] string? expectedPhase = null, CancellationToken ct = default)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.StartFakeVotingAsync(matchId, authPlayerId, expectedPhase, ct));
    }

    [HttpPost("vote")]
    public async Task<ActionResult<FakeItPublicStateDto>> CastVote(Guid matchId, [FromBody] CastFakeVoteRequest request, CancellationToken ct)
    {
        if (!TryResolvePlayerId(request.VoterId, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.CastFakeVoteAsync(matchId, authPlayerId, request.OptionId, ct));
    }

    [HttpPost("resolve-question")]
    public async Task<ActionResult<FakeItPublicStateDto>> ResolveQuestion(Guid matchId, [FromQuery] string? expectedPhase = null, CancellationToken ct = default)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.ResolveFakeQuestionAsync(matchId, authPlayerId, expectedPhase, ct));
    }

    [HttpPost("next")]
    public async Task<ActionResult<FakeItPublicStateDto>> Next(Guid matchId, [FromQuery] string? expectedPhase = null, CancellationToken ct = default)
    {
        if (!TryResolvePlayerId(null, out var authPlayerId, out var err)) return err!;
        return await ExecuteSafeAsync(() => _matchService.AdvanceFakeItAsync(matchId, authPlayerId, expectedPhase, ct));
    }
}

public sealed record SubmitFakeAnswerRequest(Guid PlayerId, string FakeText);
public sealed record CastFakeVoteRequest(Guid VoterId, Guid OptionId);
