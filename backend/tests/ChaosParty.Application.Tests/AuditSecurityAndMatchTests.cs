using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ChaosParty.Application.Matches;
using ChaosParty.Application.Rooms;
using ChaosParty.Application.Security;
using ChaosParty.Domain.Enums;
using ChaosParty.Domain.Exceptions;
using ChaosParty.Domain.MiniGames.Arcade;
using ChaosParty.Domain.MiniGames.FakeIt;
using ChaosParty.Domain.MiniGames.FindTheSpy;
using ChaosParty.Domain.MiniGames.WhoWould;
using ChaosParty.Domain.Social;

namespace ChaosParty.Application.Tests;

public class AuditSecurityAndMatchTests
{
    private static async Task<(MatchSessionService Service, MatchSessionStore Store, RoomServiceTests.InMemoryRoomRepository Repo, RoomDto Room, List<Guid> Players)> SetupMatchAsync(
        ActiveMiniGameType game = ActiveMiniGameType.SplitOrSteal,
        bool isMultiRound = false,
        int totalRounds = 4)
    {
        var repo = new RoomServiceTests.InMemoryRoomRepository();
        var notifier = new RoomServiceTests.FakeGameNotifier();
        var roomService = new RoomService(repo, notifier);
        var store = new MatchSessionStore();
        var content = GameContentProvider.CreateDefault();
        var matchService = new MatchSessionService(repo, store, notifier, content);

        var (room, players) = await CreateAndStartRoomAsync(roomService, matchService, game, isMultiRound, totalRounds);
        return (matchService, store, repo, room, players);
    }

    private static async Task<(RoomDto Room, List<Guid> Players)> CreateAndStartRoomAsync(
        RoomService roomService,
        MatchSessionService matchService,
        ActiveMiniGameType game,
        bool isMultiRound,
        int totalRounds,
        Guid? existingHostId = null)
    {
        var hostId = existingHostId ?? Guid.NewGuid();
        var room = await roomService.CreateRoomAsync(hostId, "Host");
        await roomService.SetReadyAsync(room.Id, hostId, true);
        var players = new List<Guid> { hostId };

        for (var i = 2; i <= 4; i++)
        {
            var pid = Guid.NewGuid();
            players.Add(pid);
            await roomService.JoinRoomAsync(room.Code, pid, $"P{i}");
            await roomService.SetReadyAsync(room.Id, pid, true);
        }

        await roomService.StartRoomAsync(room.Id, hostId);
        await matchService.StartMatchForRoomAsync(room.Id, game, isMultiRound, true, totalRounds);
        return (room, players);
    }

    private static string ForgeSignedToken(string rawKey, PlayerSessionTokenPayload payload)
    {
        var keyBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawKey));
        var payloadBytes = JsonSerializer.SerializeToUtf8Bytes(payload);
        using var hmac = new HMACSHA256(keyBytes);
        var sigBytes = hmac.ComputeHash(payloadBytes);
        static string B64Url(byte[] data) =>
            Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $"{B64Url(payloadBytes)}.{B64Url(sigBytes)}";
    }

    private static string SignTelegramInitData(string botToken, Dictionary<string, string> fields)
    {
        var sorted = fields.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList();
        var dataCheckString = string.Join("\n", sorted.Select(kv => $"{kv.Key}={kv.Value}"));
        using var secretHmac = new HMACSHA256(Encoding.UTF8.GetBytes("WebAppData"));
        var secretKey = secretHmac.ComputeHash(Encoding.UTF8.GetBytes(botToken));
        using var checkHmac = new HMACSHA256(secretKey);
        var hash = Convert.ToHexString(checkHmac.ComputeHash(Encoding.UTF8.GetBytes(dataCheckString))).ToLowerInvariant();
        return string.Join("&", sorted.Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}")) + $"&hash={hash}";
    }

    [Fact]
    public void PlayerAuthService_ProductionWithoutKey_ShouldThrow()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new PlayerAuthService(configuredSigningKey: null, telegramBotToken: null, isProduction: true));
    }

    [Fact]
    public void PlayerAuthService_ShortConfiguredKey_ShouldThrow()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new PlayerAuthService(configuredSigningKey: "too-short-key", telegramBotToken: null, isProduction: false));
    }

    [Fact]
    public void PlayerAuthService_KeyRotation_AcceptsPreviousKey()
    {
        const string oldKey = "old-rotation-signing-key-with-32-plus-chars-001";
        const string newKey = "new-rotation-signing-key-with-32-plus-chars-002";

        var oldAuth = new PlayerAuthService(oldKey, null);
        var session = oldAuth.IssueGuestSession(null, "Mamad");

        var rotatedAuth = new PlayerAuthService(newKey, null, previousSigningKeys: [oldKey]);
        var validated = rotatedAuth.ValidateToken(session.Token);

        Assert.NotNull(validated);
        Assert.Equal(session.PlayerId, validated!.PlayerId);
    }

    [Fact]
    public void PlayerAuthService_InvalidIssuedAtOrLifetime_ShouldBeRejected()
    {
        const string key = "valid-test-signing-key-at-least-32-characters-long";
        var auth = new PlayerAuthService(key, null);
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var pid = Guid.NewGuid();

        var zeroIat = ForgeSignedToken(key, new PlayerSessionTokenPayload(pid, "P1", 0, now + 3600, false));
        var futureIat = ForgeSignedToken(key, new PlayerSessionTokenPayload(pid, "P1", now + 600, now + 3600, false));
        var badOrder = ForgeSignedToken(key, new PlayerSessionTokenPayload(pid, "P1", now, now, false));
        var excessiveLife = ForgeSignedToken(key, new PlayerSessionTokenPayload(pid, "P1", now, now + 8 * 86400, false));

        Assert.Null(auth.ValidateToken(zeroIat));
        Assert.Null(auth.ValidateToken(futureIat));
        Assert.Null(auth.ValidateToken(badOrder));
        Assert.Null(auth.ValidateToken(excessiveLife));
    }

    [Fact]
    public void PlayerAuthService_TelegramMissingOrMalformedAuthDate_ShouldBeRejected()
    {
        const string key = "valid-test-signing-key-at-least-32-characters-long";
        const string botToken = "123456:TEST_BOT_TOKEN_FOR_UNIT_TESTS";
        var auth = new PlayerAuthService(key, botToken);

        var missingDate = SignTelegramInitData(botToken, new Dictionary<string, string>
        {
            ["user"] = "{\"id\":42,\"first_name\":\"Ali\"}"
        });
        var badDate = SignTelegramInitData(botToken, new Dictionary<string, string>
        {
            ["user"] = "{\"id\":42,\"first_name\":\"Ali\"}",
            ["auth_date"] = "not-a-number"
        });

        Assert.Null(auth.TryVerifyTelegramInitData(missingDate));
        Assert.Null(auth.TryVerifyTelegramInitData(badDate));
    }

    [Fact]
    public void MatchSessionStore_SaveCompletedSummary_WritesValidJsonAndDeduplicates()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"chaos-store-test-{Guid.NewGuid():N}");
        var historyPath = Path.Combine(tempDir, "completed-matches.json");
        try
        {
            var store = new MatchSessionStore(historyPath);
            var record = new CompletedMatchRecord(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "ABCD12",
                5,
                DateTimeOffset.UtcNow,
                [
                    new MatchPlayerScoreDto(
                        Guid.NewGuid(), "Host", "Active", 100m, 100m, 100m, 1, 0, 1, true, false, null)
                ]);

            Assert.True(store.SaveCompletedSummary(record));
            Assert.True(store.SaveCompletedSummary(record));

            var saved = JsonSerializer.Deserialize<List<CompletedMatchRecord>>(File.ReadAllText(historyPath));
            Assert.NotNull(saved);
            Assert.Single(saved!);
            Assert.Equal(record.MatchId, saved[0].MatchId);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void MatchSessionStore_SaveCompletedSummary_UnwritablePath_ReturnsFalseWithoutThrowing()
    {
        var blockerFile = Path.Combine(Path.GetTempPath(), $"chaos-blocker-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(blockerFile, "blocker");
            var store = new MatchSessionStore(Path.Combine(blockerFile, "completed.json"));
            var record = new CompletedMatchRecord(
                Guid.NewGuid(), Guid.NewGuid(), "ROOM01", 4, DateTimeOffset.UtcNow, []);

            Assert.False(store.SaveCompletedSummary(record));
        }
        finally
        {
            if (File.Exists(blockerFile))
                File.Delete(blockerFile);
        }
    }

    [Fact]
    public void GameContentProvider_CorruptJson_FallsBackWithWarning()
    {
        var badFile = Path.Combine(Path.GetTempPath(), $"chaos-bad-content-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(badFile, "{ invalid json");
            var provider = GameContentProvider.LoadFromPaths(badFile);

            Assert.False(provider.LoadedFromFile);
            Assert.False(string.IsNullOrWhiteSpace(provider.LoadWarning));
        }
        finally
        {
            if (File.Exists(badFile))
                File.Delete(badFile);
        }
    }

    [Fact]
    public async Task FindTheSpy_Timers_MatchEstablishedRules_80sAnd10s()
    {
        var (svc, store, _, _, players) = await SetupMatchAsync(ActiveMiniGameType.FindTheSpy, isMultiRound: false);
        var matchId = store.GetAll().Single().MatchId;

        await svc.StartCluesAsync(matchId, players[0]);

        for (var i = 0; i < 12; i++)
        {
            var (pub, _) = svc.GetStateForPlayer(matchId, players[0]);
            Assert.Equal(FindTheSpyPhase.ClueSubmission, pub.Phase);
            await svc.SubmitClueAsync(matchId, pub.CurrentTurnPlayerId!.Value, $"clue-{i}");
        }

        Assert.Equal(80, svc.GetTimerState(matchId).DurationSeconds);

        await svc.EnterVotePreparationAsync(matchId, players[0]);
        Assert.Equal(10, svc.GetTimerState(matchId).DurationSeconds);
    }

    [Fact]
    public async Task MarkPlayerDisconnectedByRoomCode_UsesGracePeriodAndOnlyAffectsTargetRoom()
    {
        var repo = new RoomServiceTests.InMemoryRoomRepository();
        var notifier = new RoomServiceTests.FakeGameNotifier();
        var roomService = new RoomService(repo, notifier);
        var store = new MatchSessionStore();
        var matchService = new MatchSessionService(repo, store, notifier, GameContentProvider.CreateDefault());

        var sharedPlayer = Guid.NewGuid();
        var (roomA, _) = await CreateAndStartRoomAsync(roomService, matchService, ActiveMiniGameType.SplitOrSteal, false, 1, sharedPlayer);
        var (roomB, _) = await CreateAndStartRoomAsync(roomService, matchService, ActiveMiniGameType.SplitOrSteal, false, 1, sharedPlayer);

        var sessionA = store.GetAll().Single(s => s.RoomId == roomA.Id);
        var sessionB = store.GetAll().Single(s => s.RoomId == roomB.Id);

        await matchService.MarkPlayerDisconnectedByRoomCodeAsync(roomA.Code, sharedPlayer);

        // Immediately within grace period: still Active in both, only Room A has pending disconnect
        Assert.True(sessionA.PendingDisconnectDeadlines.ContainsKey(sharedPlayer));
        Assert.False(sessionB.PendingDisconnectDeadlines.ContainsKey(sharedPlayer));
        Assert.Equal("Active", matchService.GetMatchOverview(sessionA.MatchId).Leaderboard.Single(p => p.PlayerId == sharedPlayer).Status);

        // Simulate grace expiry
        sessionA.PendingDisconnectDeadlines[sharedPlayer] = DateTimeOffset.UtcNow.AddSeconds(-1);
        await matchService.ProcessExpiredDisconnectGraceAsync(sessionA.MatchId, sharedPlayer);

        var statusInA = matchService.GetMatchOverview(sessionA.MatchId).Leaderboard.Single(p => p.PlayerId == sharedPlayer).Status;
        var statusInB = matchService.GetMatchOverview(sessionB.MatchId).Leaderboard.Single(p => p.PlayerId == sharedPlayer).Status;

        Assert.Equal("Disconnected", statusInA);
        Assert.Equal("Active", statusInB);
    }

    [Fact]
    public async Task HostDisconnect_TransfersHostToNextActivePlayer()
    {
        var (svc, store, _, _, players) = await SetupMatchAsync(ActiveMiniGameType.SplitOrSteal, isMultiRound: false);
        var matchId = store.GetAll().Single().MatchId;
        var originalHost = players[0];

        Assert.Equal(originalHost, svc.GetMatchOverview(matchId).HostPlayerId);

        await svc.MarkPlayerDisconnectedAsync(matchId, originalHost, force: true);

        var newHost = svc.GetMatchOverview(matchId).HostPlayerId;
        Assert.NotEqual(originalHost, newHost);
        Assert.Contains(newHost, players);

        // New host can advance the match without UnauthorizedAccessException
        var pub = await svc.AdvanceArcadeAsync(matchId, requestingPlayerId: newHost);
        Assert.NotNull(pub);
    }

    [Fact]
    public async Task HotPotato_DisconnectHolder_DoesNotPassBombAway()
    {
        var (svc, store, _, _, players) = await SetupMatchAsync(ActiveMiniGameType.HotPotato, isMultiRound: false);
        var matchId = store.GetAll().Single().MatchId;
        var (pubBefore, _) = svc.GetArcadeStateForPlayer(matchId, players[0]);
        var holder = pubBefore.State.ActiveActorIds[0];

        await svc.MarkPlayerDisconnectedAsync(matchId, holder, force: true);

        var (pubAfter, _) = svc.GetArcadeStateForPlayer(matchId, players[0]);
        Assert.Equal(holder, pubAfter.State.ActiveActorIds[0]);
    }

    [Fact]
    public async Task HeistCrew_DisconnectMidRaid_ForfeitsCurrentRaidAndBlocksRejoinExploit()
    {
        var (svc, store, _, _, players) = await SetupMatchAsync(ActiveMiniGameType.HeistCrew, isMultiRound: false);
        var matchId = store.GetAll().Single().MatchId;
        var cheater = players[0];

        await svc.MarkPlayerDisconnectedAsync(matchId, cheater, force: true);
        await svc.ReconnectPlayerAsync(matchId, cheater);

        await Assert.ThrowsAsync<DomainException>(() =>
            svc.SubmitArcadeActionAsync(matchId, new ArcadeActionInput(cheater, "SUBMIT", Choice: "ESCAPE")));
    }

    [Fact]
    public async Task MinorityRule_AllPlayersInactive_ReceiveZeroCp()
    {
        var (svc, store, _, _, players) = await SetupMatchAsync(ActiveMiniGameType.MinorityRule, isMultiRound: false);
        var matchId = store.GetAll().Single().MatchId;

        var safety = 0;
        while (svc.GetMatchOverview(matchId).Status != MatchStatus.Completed && safety++ < 20)
            await svc.AdvanceArcadeAsync(matchId, players[0]);

        var board = svc.GetMatchOverview(matchId).Leaderboard;
        Assert.All(board, p => Assert.Equal(0m, p.TotalCp));
    }

    [Fact]
    public async Task SendChatMessage_EnforcesServerChannelInsteadOfClientRequest()
    {
        var (svc, store, _, _, players) = await SetupMatchAsync(ActiveMiniGameType.SplitOrSteal, isMultiRound: false);
        var matchId = store.GetAll().Single().MatchId;

        var msg = await svc.SendChatMessageAsync(matchId, players[0], "سلام میز", requestedChannel: "room");
        Assert.Equal("table", msg.Channel);
    }

    [Fact]
    public async Task DramaLlama_BlockedSameRoundByBossLion_AllowedBetweenRounds()
    {
        var (svc, store, _, _, players) = await SetupMatchAsync(ActiveMiniGameType.SplitOrSteal, isMultiRound: true, totalRounds: 4);
        var session = store.GetAll().Single();
        var matchId = session.MatchId;

        session.PermanentRoles[players[0]] = new AssignedPermanentRole(players[0], PermanentCharacterRole.DramaLlama);
        session.PermanentRoles[players[1]] = new AssignedPermanentRole(players[1], PermanentCharacterRole.BossLion);

        await svc.UsePermanentRolePowerAsync(matchId, players[1], null);
        await Assert.ThrowsAsync<DomainException>(() =>
            svc.UsePermanentRolePowerAsync(matchId, players[0], players[1]));

        var safety = 0;
        while (svc.GetMatchOverview(matchId).Status != MatchStatus.RoundResults && safety++ < 40)
        {
            var ov = svc.GetMatchOverview(matchId);
            switch (ov.CurrentMiniGame)
            {
                case ActiveMiniGameType.FindTheSpy:
                    {
                        var (fts, _) = svc.GetStateForPlayer(matchId, players[0]);
                        if (fts.Phase == FindTheSpyPhase.RoleReveal)
                            await svc.StartCluesAsync(matchId, players[0]);
                        else if (fts.Phase == FindTheSpyPhase.ClueSubmission)
                            await svc.SubmitClueAsync(matchId, fts.CurrentTurnPlayerId!.Value, $"clue-{safety}");
                        else if (fts.Phase == FindTheSpyPhase.DiscussionAndVoting)
                            await svc.EnterVotePreparationAsync(matchId, players[0]);
                        else if (fts.Phase is FindTheSpyPhase.VotePreparation or FindTheSpyPhase.RunoffVoting)
                            await svc.ResolveVotingAsync(matchId, players[0]);
                        break;
                    }
                case ActiveMiniGameType.FakeIt:
                    {
                        var fk = svc.GetFakeItState(matchId);
                        if (fk.Phase == FakeItPhase.QuestionReveal)
                            await svc.StartFakeSubmissionAsync(matchId, players[0]);
                        else if (fk.Phase == FakeItPhase.FakeSubmission)
                        {
                            await svc.SubmitFakeAnswerAsync(matchId, players[0], $"fake-a-{safety}");
                            await svc.SubmitFakeAnswerAsync(matchId, players[1], $"fake-b-{safety}");
                            await svc.StartFakeVotingAsync(matchId, players[0]);
                        }
                        else if (fk.Phase == FakeItPhase.Voting)
                        {
                            await svc.CastFakeVoteAsync(matchId, players[0], fk.Options[0].OptionId);
                            await svc.ResolveFakeQuestionAsync(matchId, players[0]);
                        }
                        else if (fk.Phase == FakeItPhase.QuestionResult)
                            await svc.AdvanceFakeItAsync(matchId, players[0]);
                        break;
                    }
                case ActiveMiniGameType.WhoWould:
                    {
                        var ww = svc.GetWhoWouldState(matchId);
                        if (ww.Phase == WhoWouldPhase.QuestionReveal)
                            await svc.StartWhoWouldSelectionAsync(matchId, players[0]);
                        else if (ww.Phase == WhoWouldPhase.Selection)
                        {
                            await svc.SubmitWhoWouldSelectionAsync(matchId, players[0], players[1]);
                            await svc.ResolveWhoWouldQuestionAsync(matchId, players[0]);
                        }
                        else if (ww.Phase == WhoWouldPhase.QuestionResult)
                            await svc.AdvanceWhoWouldAsync(matchId, players[0]);
                        break;
                    }
                default:
                    await svc.AdvanceArcadeAsync(matchId, players[0]);
                    break;
            }
        }

        Assert.Equal(MatchStatus.RoundResults, svc.GetMatchOverview(matchId).Status);

        await svc.UsePermanentRolePowerAsync(matchId, players[0], players[1]);
        Assert.Equal(players[1], session.PendingNextRoundHotTargetPlayerId);
    }
}