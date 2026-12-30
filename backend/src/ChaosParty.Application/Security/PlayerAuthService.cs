using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ChaosParty.Application.Security;

public sealed record PlayerSessionTokenPayload(
    Guid PlayerId,
    string DisplayName,
    long IssuedAtUnix,
    long ExpiresAtUnix,
    bool IsTelegramVerified);

public sealed record IssuedSessionDto(
    Guid PlayerId,
    string DisplayName,
    string Token,
    bool IsTelegramVerified);

public sealed class PlayerAuthService
{
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromDays(7);
    private static readonly TimeSpan MaxClockSkew = TimeSpan.FromMinutes(5);
    private const int MinSecretLength = 32;

    private readonly byte[] _primarySigningKey;
    private readonly IReadOnlyList<byte[]> _validationKeys;
    private readonly string? _telegramBotToken;
    private readonly ILogger<PlayerAuthService> _logger;

    public PlayerAuthService(
        string? configuredSigningKey,
        string? telegramBotToken,
        string? keyFilePath = null,
        bool isProduction = false,
        IEnumerable<string>? previousSigningKeys = null,
        ILogger<PlayerAuthService>? logger = null)
    {
        _logger = logger ?? NullLogger<PlayerAuthService>.Instance;
        _telegramBotToken = string.IsNullOrWhiteSpace(telegramBotToken) ? null : telegramBotToken.Trim();
        _primarySigningKey = ResolvePrimarySigningKey(configuredSigningKey, keyFilePath, isProduction);

        var keys = new List<byte[]> { _primarySigningKey };
        if (previousSigningKeys is not null)
        {
            foreach (var prev in previousSigningKeys.Where(k => !string.IsNullOrWhiteSpace(k)))
            {
                keys.Add(DeriveKeyBytes(prev.Trim()));
            }
        }
        _validationKeys = keys;
    }

    public IssuedSessionDto IssueGuestSession(Guid? existingAuthenticatedPlayerId, string? displayName, bool preserveTelegramVerified = false)
    {
        var pid = existingAuthenticatedPlayerId.HasValue && existingAuthenticatedPlayerId.Value != Guid.Empty
            ? existingAuthenticatedPlayerId.Value
            : Guid.NewGuid();
        var cleanName = SanitizeDisplayName(displayName, "Player");
        var token = SignPayload(pid, cleanName, isTelegramVerified: preserveTelegramVerified);
        return new IssuedSessionDto(pid, cleanName, token, preserveTelegramVerified);
    }

    public IssuedSessionDto? TryVerifyTelegramInitData(string initData)
    {
        if (string.IsNullOrWhiteSpace(initData) || string.IsNullOrWhiteSpace(_telegramBotToken))
            return null;

        var parsed = HttpUtility.ParseQueryString(initData);
        var hash = parsed["hash"];
        if (string.IsNullOrWhiteSpace(hash))
            return null;

        // Mandatory auth_date check (prevents replay bypass when auth_date is omitted/malformed)
        if (!long.TryParse(parsed["auth_date"], out var authDate))
        {
            _logger.LogWarning("Telegram initData rejected: missing or non-numeric auth_date.");
            return null;
        }

        var age = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - authDate;
        if (age > 86400 || age < -300)
        {
            _logger.LogWarning("Telegram initData rejected: auth_date outside allowed window (age={Age}s).", age);
            return null;
        }

        var keys = parsed.AllKeys
            .Where(k => !string.IsNullOrWhiteSpace(k) && !string.Equals(k, "hash", StringComparison.Ordinal))
            .OrderBy(k => k, StringComparer.Ordinal)
            .ToList();

        var dataCheckString = string.Join("\n", keys.Select(k => $"{k}={parsed[k]}"));

        using var secretHmac = new HMACSHA256(Encoding.UTF8.GetBytes("WebAppData"));
        var secretKey = secretHmac.ComputeHash(Encoding.UTF8.GetBytes(_telegramBotToken));

        using var checkHmac = new HMACSHA256(secretKey);
        var computed = Convert.ToHexString(checkHmac.ComputeHash(Encoding.UTF8.GetBytes(dataCheckString))).ToLowerInvariant();
        var provided = hash.Trim().ToLowerInvariant();

        if (computed.Length != provided.Length ||
            !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(computed), Encoding.UTF8.GetBytes(provided)))
        {
            _logger.LogWarning("Telegram initData rejected: signature mismatch.");
            return null;
        }

        var userJson = parsed["user"];
        if (string.IsNullOrWhiteSpace(userJson))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(userJson);
            var root = doc.RootElement;
            if (!root.TryGetProperty("id", out var idEl))
                return null;

            var tgUserId = idEl.GetRawText();
            var firstName = root.TryGetProperty("first_name", out var fnEl) ? fnEl.GetString() : null;
            var username = root.TryGetProperty("username", out var unEl) ? unEl.GetString() : null;
            var displayName = SanitizeDisplayName(
                !string.IsNullOrWhiteSpace(firstName) ? firstName : username,
                $"TG_{tgUserId}");

            var deterministicGuid = DeriveDeterministicGuid($"telegram-user:{tgUserId}");
            var token = SignPayload(deterministicGuid, displayName, isTelegramVerified: true);
            return new IssuedSessionDto(deterministicGuid, displayName, token, true);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Telegram initData rejected: malformed user JSON.");
            return null;
        }
    }

    public PlayerSessionTokenPayload? ValidateToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        var parts = token.Trim().Split('.');
        if (parts.Length != 2)
        {
            _logger.LogWarning("Session token rejected: invalid segment count.");
            return null;
        }

        try
        {
            var payloadBytes = Base64UrlDecode(parts[0]);
            var sigBytes = Base64UrlDecode(parts[1]);

            var signatureValid = false;
            foreach (var key in _validationKeys)
            {
                using var hmac = new HMACSHA256(key);
                var expectedSig = hmac.ComputeHash(payloadBytes);
                if (expectedSig.Length == sigBytes.Length &&
                    CryptographicOperations.FixedTimeEquals(expectedSig, sigBytes))
                {
                    signatureValid = true;
                    break;
                }
            }

            if (!signatureValid)
            {
                _logger.LogWarning("Session token rejected: signature verification failed.");
                return null;
            }

            var payload = JsonSerializer.Deserialize<PlayerSessionTokenPayload>(payloadBytes);
            if (payload is null || payload.PlayerId == Guid.Empty)
            {
                _logger.LogWarning("Session token rejected: missing or empty PlayerId.");
                return null;
            }

            var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var skewSec = (long)MaxClockSkew.TotalSeconds;
            var maxLifetimeSec = (long)(TokenLifetime + MaxClockSkew).TotalSeconds;

            if (payload.IssuedAtUnix <= 0 ||
                payload.IssuedAtUnix > nowUnix + skewSec ||
                payload.ExpiresAtUnix <= payload.IssuedAtUnix ||
                payload.ExpiresAtUnix - payload.IssuedAtUnix > maxLifetimeSec ||
                payload.ExpiresAtUnix <= nowUnix)
            {
                _logger.LogWarning("Session token rejected for player {PlayerId}: timestamp bounds invalid or expired.", payload.PlayerId);
                return null;
            }

            return payload;
        }
        catch (FormatException)
        {
            _logger.LogWarning("Session token rejected: invalid Base64Url encoding.");
            return null;
        }
        catch (JsonException)
        {
            _logger.LogWarning("Session token rejected: invalid payload JSON.");
            return null;
        }
    }

    private string SignPayload(Guid playerId, string displayName, bool isTelegramVerified)
    {
        var now = DateTimeOffset.UtcNow;
        var payload = new PlayerSessionTokenPayload(
            playerId,
            displayName,
            now.ToUnixTimeSeconds(),
            now.Add(TokenLifetime).ToUnixTimeSeconds(),
            isTelegramVerified);

        var payloadBytes = JsonSerializer.SerializeToUtf8Bytes(payload);
        using var hmac = new HMACSHA256(_primarySigningKey);
        var sigBytes = hmac.ComputeHash(payloadBytes);
        return $"{Base64UrlEncode(payloadBytes)}.{Base64UrlEncode(sigBytes)}";
    }

    private byte[] ResolvePrimarySigningKey(string? configured, string? keyFilePath, bool isProduction)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            var trimmed = configured.Trim();
            if (trimmed.Length < MinSecretLength)
            {
                throw new InvalidOperationException(
                    $"Auth:SigningKey must be at least {MinSecretLength} characters long.");
            }
            return DeriveKeyBytes(trimmed);
        }

        if (isProduction)
        {
            throw new InvalidOperationException(
                "Auth:SigningKey is required in Production. Configure it via environment variable Auth__SigningKey or a secret provider.");
        }

        if (!string.IsNullOrWhiteSpace(keyFilePath))
        {
            try
            {
                var dir = Path.GetDirectoryName(keyFilePath);
                if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);

                if (File.Exists(keyFilePath))
                {
                    var stored = File.ReadAllText(keyFilePath).Trim();
                    var decoded = Convert.FromBase64String(stored);
                    if (decoded.Length >= 32)
                        return decoded;
                }

                var fresh = RandomNumberGenerator.GetBytes(32);
                File.WriteAllText(keyFilePath, Convert.ToBase64String(fresh));
                _logger.LogWarning("Generated local development signing key file. Never commit App_Data/signing.key.");
                return fresh;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to read/write local development signing key file; using ephemeral dev key.");
            }
        }

        return RandomNumberGenerator.GetBytes(32);
    }

    private static byte[] DeriveKeyBytes(string raw) => SHA256.HashData(Encoding.UTF8.GetBytes(raw));

    private static string SanitizeDisplayName(string? name, string fallback)
    {
        var clean = string.IsNullOrWhiteSpace(name) ? fallback : name.Trim();
        return clean.Length > 32 ? clean[..32] : clean;
    }

    private static Guid DeriveDeterministicGuid(string seed)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        Span<byte> bytes = stackalloc byte[16];
        hash.AsSpan(0, 16).CopyTo(bytes);
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x40);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes);
    }

    private static string Base64UrlEncode(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string input)
    {
        var s = input.Replace('-', '+').Replace('_', '/');
        var pad = (4 - (s.Length % 4)) % 4;
        if (pad > 0) s = s.PadRight(s.Length + pad, '=');
        return Convert.FromBase64String(s);
    }
}