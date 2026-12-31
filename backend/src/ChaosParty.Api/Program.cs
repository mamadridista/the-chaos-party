using System.Net;
using System.Threading.RateLimiting;
using ChaosParty.Api.Hubs;
using ChaosParty.Api.Realtime;
using ChaosParty.Api.Security;
using ChaosParty.Application.Matches;
using ChaosParty.Application.Realtime;
using ChaosParty.Application.Rooms;
using ChaosParty.Application.Security;
using ChaosParty.Infrastructure;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);

var dataDir = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
var gameContent = GameContentProvider.LoadFromPaths(
    Path.Combine(builder.Environment.ContentRootPath, "Content", "game-content.json"),
    Path.Combine(AppContext.BaseDirectory, "Content", "game-content.json"));

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddSignalR();

var knownProxies = builder.Configuration
    .GetSection("ReverseProxy:KnownProxies")
    .Get<string[]>() ?? [];

var trustAllProxies = builder.Configuration.GetValue<bool>("ReverseProxy:TrustAllProxies");

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 2;

    if (trustAllProxies)
    {
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
    }
    else
    {
        foreach (var proxyIp in knownProxies)
        {
            if (IPAddress.TryParse(proxyIp?.Trim(), out var ip))
                options.KnownProxies.Add(ip);
        }
    }
});

builder.Services.AddSingleton(gameContent);

builder.Services.AddSingleton<PlayerAuthService>(sp =>
{
    var logger = sp.GetRequiredService<ILogger<PlayerAuthService>>();
    var previousKeys = builder.Configuration
        .GetSection("Auth:PreviousSigningKeys")
        .Get<string[]>();

    return new PlayerAuthService(
        configuredSigningKey: builder.Configuration["Auth:SigningKey"],
        telegramBotToken: builder.Configuration["Telegram:BotToken"],
        keyFilePath: builder.Environment.IsDevelopment() ? Path.Combine(dataDir, "signing.key") : null,
        isProduction: builder.Environment.IsProduction(),
        previousSigningKeys: previousKeys,
        logger: logger);
});

builder.Services.AddSingleton<MatchSessionStore>(sp =>
{
    var logger = sp.GetRequiredService<ILogger<MatchSessionStore>>();
    return new MatchSessionStore(Path.Combine(dataDir, "completed-matches.json"), logger);
});

builder.Services.AddSingleton<HubConnectionTracker>();
builder.Services.AddScoped<MatchSessionService>();
builder.Services.AddScoped<IGameNotifier, SignalRGameNotifier>();
builder.Services.AddScoped<RoomService>();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<MatchPhaseTimerService>();
builder.Services.AddHostedService<ChaosParty.Api.Telegram.TelegramBotService>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new { error = "تعداد درخواست‌ها بیش از حد مجاز است. لطفاً کمی صبر کنید." },
            cancellationToken);
    };

    // محدودیت سراسری روی تمام endpointهای API (اتاق، مسابقه، چت، اکشن‌های بازی)
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        var key = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: key,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 180,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });

    // محدودیت سخت‌گیرانه‌تر برای endpointهای احراز هویت
    options.AddPolicy("AuthPolicy", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

var configuredOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>()?
    .Where(o => !string.IsNullOrWhiteSpace(o))
    .Select(o => o.Trim().TrimEnd('/'))
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray() ?? [];

if (configuredOrigins.Length == 0 && builder.Environment.IsDevelopment())
{
    configuredOrigins = ["http://localhost:5173", "http://localhost:3000"];
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        if (configuredOrigins.Length > 0)
        {
            policy
                .WithOrigins(configuredOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
    });
});

var app = builder.Build();

// اعتبارسنجی سریع کلید امضا هنگام بالا آمدن سرور (Fail-Fast در Production)
_ = app.Services.GetRequiredService<PlayerAuthService>();

if (app.Environment.IsProduction() && configuredOrigins.Length == 0)
{
    app.Logger.LogWarning(
        "Cors:AllowedOrigins is empty in Production. Cross-origin browser requests will be rejected until configured.");
}

if (!gameContent.LoadedFromFile)
{
    app.Logger.LogWarning(
        "Game content JSON could not be loaded; running with built-in fallback content ({Source}). Details: {Warning}",
        gameContent.SourceInfo,
        gameContent.LoadWarning ?? "none");
}

app.Logger.LogInformation(
    "Game content loaded ({LoadedFromFile}): {Source} | Spy={Spy}, FakeIt={FakeIt}, WhoWould={WhoWould}, Minority={Minority}, Court={Court}",
    gameContent.LoadedFromFile,
    gameContent.SourceInfo,
    gameContent.SpyWordBank.Count,
    gameContent.FakeItPromptBank.Count,
    gameContent.WhoWouldPromptBank.Count,
    gameContent.MinorityPromptBank.Count,
    gameContent.ChaosCourtCaseBank.Count);

app.UseForwardedHeaders();

app.UseExceptionHandler(exceptionApp =>
{
    exceptionApp.Run(async context =>
    {
        var feature = context.Features.Get<IExceptionHandlerFeature>();
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("GlobalExceptionHandler");
        if (feature?.Error is not null)
        {
            logger.LogError(feature.Error, "Unhandled exception for {Method} {Path}",
                context.Request.Method, context.Request.Path);
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new
        {
            error = "خطای داخلی سرور رخ داد. لطفاً دوباره تلاش کنید."
        });
    });
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHttpsRedirection();
}

app.UseCors("FrontendPolicy");
app.UseRateLimiter();
app.UseMiddleware<PlayerTokenMiddleware>();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapControllers();
app.MapFallbackToFile("index.html");
app.MapHub<ChaosPartyHub>("/hubs/chaos-party");

app.Run();