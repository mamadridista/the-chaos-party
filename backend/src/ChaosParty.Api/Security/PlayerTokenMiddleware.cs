using ChaosParty.Application.Security;

namespace ChaosParty.Api.Security;

public sealed class PlayerTokenMiddleware
{
    public const string PlayerIdItemKey = "AuthenticatedPlayerId";
    public const string DisplayNameItemKey = "AuthenticatedDisplayName";
    public const string IsTelegramVerifiedItemKey = "AuthenticatedIsTelegramVerified";

    private readonly RequestDelegate _next;
    private readonly ILogger<PlayerTokenMiddleware> _logger;

    public PlayerTokenMiddleware(RequestDelegate next, ILogger<PlayerTokenMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, PlayerAuthService authService)
    {
        var token = ExtractToken(context.Request);
        if (!string.IsNullOrWhiteSpace(token))
        {
            var payload = authService.ValidateToken(token);
            if (payload is not null)
            {
                context.Items[PlayerIdItemKey] = payload.PlayerId;
                context.Items[DisplayNameItemKey] = payload.DisplayName;
                context.Items[IsTelegramVerifiedItemKey] = payload.IsTelegramVerified;
            }
            else
            {
                _logger.LogWarning("Invalid session token presented for {Method} {Path} from {RemoteIp}",
                    context.Request.Method, context.Request.Path, context.Connection.RemoteIpAddress);
            }
        }

        await _next(context);
    }

    public static string? ExtractToken(HttpRequest request)
    {
        if (request.Headers.TryGetValue("Authorization", out var authHeader))
        {
            var raw = authHeader.ToString();
            if (raw.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                return raw["Bearer ".Length..].Trim();
        }
        if (request.Headers.TryGetValue("X-Player-Token", out var customHeader))
        {
            var raw = customHeader.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(raw)) return raw;
        }
        // Restrict query-string token extraction strictly to SignalR hub endpoints
        if (request.Path.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase) &&
            request.Query.TryGetValue("access_token", out var queryToken))
        {
            var raw = queryToken.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(raw)) return raw;
        }
        return null;
    }
}

public static class HttpContextPlayerExtensions
{
    public static Guid? GetAuthenticatedPlayerId(this HttpContext context) =>
        context.Items.TryGetValue(PlayerTokenMiddleware.PlayerIdItemKey, out var value) && value is Guid id ? id : null;

    public static bool GetAuthenticatedIsTelegramVerified(this HttpContext context) =>
        context.Items.TryGetValue(PlayerTokenMiddleware.IsTelegramVerifiedItemKey, out var value) && value is bool v && v;
}