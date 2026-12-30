using ChaosParty.Api.Security;
using ChaosParty.Application.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ChaosParty.Api.Controllers;

[ApiController]
[Route("api/auth")]
[EnableRateLimiting("AuthPolicy")]
public sealed class AuthController : ControllerBase
{
    private readonly PlayerAuthService _authService;
    private readonly ILogger<AuthController> _logger;

    public AuthController(PlayerAuthService authService, ILogger<AuthController> logger)
    {
        _authService = authService;
        _logger = logger;
    }

    [HttpPost("session")]
    public ActionResult<IssuedSessionDto> CreateOrRefreshSession([FromBody] CreateSessionRequest? request)
    {
        if (!string.IsNullOrWhiteSpace(request?.TelegramInitData))
        {
            var verified = _authService.TryVerifyTelegramInitData(request.TelegramInitData);
            if (verified is null)
            {
                _logger.LogWarning("Rejected invalid Telegram initData from {RemoteIp}", HttpContext.Connection.RemoteIpAddress);
                return Unauthorized(new { error = "احراز هویت تلگرام معتبر نیست یا منقضی شده است." });
            }
            return Ok(verified);
        }

        var existingAuthId = HttpContext.GetAuthenticatedPlayerId();
        var preserveTelegram = existingAuthId.HasValue && HttpContext.GetAuthenticatedIsTelegramVerified();
        return Ok(_authService.IssueGuestSession(existingAuthId, request?.DisplayName, preserveTelegram));
    }
}

public sealed record CreateSessionRequest(string? DisplayName = null, string? TelegramInitData = null);