using ChaosParty.Application.Matches;
using ChaosParty.Application.Rooms;

namespace ChaosParty.Api.Realtime;

public sealed class MatchPhaseTimerService : BackgroundService
{
    private readonly MatchSessionStore _store;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<MatchPhaseTimerService> _logger;

    public MatchPhaseTimerService(
        MatchSessionStore store,
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<MatchPhaseTimerService> logger)
    {
        _store = store;
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // در معماری چندنمونه‌ای باید Deployment:EnableStartupOrphanRoomCleanup را false قرار دهید
        var enableStartupCleanup = _configuration.GetValue("Deployment:EnableStartupOrphanRoomCleanup", true);
        if (enableStartupCleanup)
        {
            try
            {
                using var startupScope = _scopeFactory.CreateScope();
                var roomRepo = startupScope.ServiceProvider.GetRequiredService<IRoomRepository>();
                var closed = await roomRepo.CloseOrphanedActiveRoomsAsync(stoppingToken);
                if (closed > 0)
                    _logger.LogWarning("Closed {Count} orphaned Starting/InProgress room(s) left over from previous server run.", closed);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to clean up orphaned active rooms on startup.");
            }
        }
        else
        {
            _logger.LogInformation("Startup orphan room cleanup is disabled (Deployment:EnableStartupOrphanRoomCleanup=false).");
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        var tickCount = 0;

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            tickCount++;
            if (tickCount % 60 == 0)
            {
                var purgedRoomIds = _store.PurgeExpiredSessions(TimeSpan.FromHours(2), TimeSpan.FromHours(4));
                if (purgedRoomIds.Count > 0)
                {
                    _logger.LogInformation("Purged {Count} expired match sessions from memory.", purgedRoomIds.Count);
                    using var cleanupScope = _scopeFactory.CreateScope();
                    var cleanupService = cleanupScope.ServiceProvider.GetRequiredService<MatchSessionService>();
                    foreach (var roomId in purgedRoomIds)
                    {
                        await cleanupService.CloseAbandonedRoomSafeAsync(roomId, stoppingToken);
                    }
                }
            }

            var now = DateTimeOffset.UtcNow;
            var dueTimers = new List<(Guid MatchId, int Version)>();
            var dueDisconnects = new List<(Guid MatchId, Guid PlayerId)>();

            foreach (var session in _store.GetAll())
            {
                lock (session.SyncRoot)
                {
                    if (session.AutoTimersEnabled &&
                        session.PhaseDeadlineUtc.HasValue &&
                        session.PhaseDeadlineUtc.Value <= now)
                    {
                        dueTimers.Add((session.MatchId, session.PhaseTimerVersion));
                    }

                    foreach (var (pid, deadline) in session.PendingDisconnectDeadlines)
                    {
                        if (deadline <= now)
                            dueDisconnects.Add((session.MatchId, pid));
                    }
                }
            }

            if (dueDisconnects.Count > 0)
            {
                using var dcScope = _scopeFactory.CreateScope();
                var dcService = dcScope.ServiceProvider.GetRequiredService<MatchSessionService>();
                foreach (var (matchId, playerId) in dueDisconnects)
                {
                    try
                    {
                        await dcService.ProcessExpiredDisconnectGraceAsync(matchId, playerId, stoppingToken);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Disconnect grace processing failed for match {MatchId}, player {PlayerId}", matchId, playerId);
                    }
                }
            }

            if (dueTimers.Count == 0) continue;

            var parallelOptions = new ParallelOptions
            {
                MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount * 2),
                CancellationToken = stoppingToken
            };

            try
            {
                await Parallel.ForEachAsync(dueTimers, parallelOptions, async (item, ct) =>
                {
                    using var scope = _scopeFactory.CreateScope();
                    var matchService = scope.ServiceProvider.GetRequiredService<MatchSessionService>();

                    try
                    {
                        await matchService.HandleExpiredTimerAsync(item.MatchId, item.Version, ct);
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        // shutting down
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Timer tick failed for match {MatchId}", item.MatchId);
                    }
                });
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }
}