using ChaosParty.Domain.Exceptions;
using ChaosParty.Domain.Social;

namespace ChaosParty.Domain.Tests;

public class SocialSystemsTests
{
    [Fact]
    public void TemporaryRole_ShouldExpireAtEndOfRound()
    {
        var engine = new SocialMatchEngine();
        var playerId = Guid.NewGuid();

        var role = engine.AssignTemporaryRole(2, playerId, TemporaryRoleType.Guardian);
        Assert.False(role.IsExpired);

        engine.ExpireRoundRolesAndMissions(2);
        Assert.True(role.IsExpired);
        Assert.Throws<DomainException>(() => role.MarkAbilityUsed());
    }

    [Fact]
    public void AssignMission_SecondMissionInSameRound_ShouldThrow()
    {
        var engine = new SocialMatchEngine();
        var playerId = Guid.NewGuid();

        var m1 = engine.AssignMission(1, playerId, "TOP_3", MissionType.Public);
        Assert.Equal(20m, m1.RewardCp);

        Assert.Throws<DomainException>(() =>
            engine.AssignMission(1, playerId, "SECRET_1", MissionType.Secret));
    }

    [Fact]
    public void AutomaticAlliances_FivePlayers_ShouldFormOnePairAndOneTrio()
    {
        var engine = new SocialMatchEngine();
        var cpMap = new Dictionary<Guid, decimal>
        {
            [Guid.NewGuid()] = 300m,
            [Guid.NewGuid()] = 250m,
            [Guid.NewGuid()] = 200m,
            [Guid.NewGuid()] = 150m,
            [Guid.NewGuid()] = 100m
        };

        var alliances = engine.CreateRoundAlliances(4, cpMap);

        Assert.Equal(2, alliances.Count);
        Assert.Contains(alliances, a => a.MemberIds.Count == 2);
        Assert.Contains(alliances, a => a.MemberIds.Count == 3);
    }

    [Fact]
    public void Betrayal_SecondBetrayalInSameMatch_ShouldThrow()
    {
        var engine = new SocialMatchEngine();
        var p1 = Guid.NewGuid();
        var p2 = Guid.NewGuid();
        var p3 = Guid.NewGuid();
        var p4 = Guid.NewGuid();

        var alliances = engine.CreateRoundAlliances(4, new Dictionary<Guid, decimal>
        {
            [p1] = 400m,
            [p2] = 300m,
            [p3] = 200m,
            [p4] = 100m
        });

        var firstAlliance = alliances[0];
        var record = engine.ExecuteBetrayal(4, firstAlliance.MemberIds[0], firstAlliance.MemberIds[1]);
        Assert.Equal(30m, record.RewardCp);

        Assert.Throws<DomainException>(() =>
            engine.ExecuteBetrayal(4, firstAlliance.MemberIds[0], firstAlliance.MemberIds[1]));
    }

    [Fact]
    public void UseCard_SecondCardInSameRoundOrWhileJailed_ShouldThrow()
    {
        var engine = new SocialMatchEngine();
        var playerId = Guid.NewGuid();

        var c1 = engine.GrantCard(playerId, PowerCardType.Shield, roundNumber: 2);
        var c2 = engine.GrantCard(playerId, PowerCardType.SpyGlass, roundNumber: 2);

        // بازیکن زندانی نمی‌تواند کارت استفاده کند
        Assert.Throws<DomainException>(() => engine.UseCard(playerId, c1.CardId, roundNumber: 3, isPlayerJailed: true));

        // کارت اول در راند ۳ مجاز است
        engine.UseCard(playerId, c1.CardId, roundNumber: 3, isPlayerJailed: false);
        Assert.True(c1.IsUsed);

        // کارت دوم در همان راند ۳ رد می‌شود
        Assert.Throws<DomainException>(() => engine.UseCard(playerId, c2.CardId, roundNumber: 3, isPlayerJailed: false));
    }

    [Fact]
    public void ChaosVote_Tie_ShouldResolveDeterministicallyWithSeed()
    {
        var p1 = Guid.NewGuid();
        var p2 = Guid.NewGuid();
        var options = new[] { "FREE_CARD", "DOUBLE_MISSION" };

        var vote1 = new ChaosVoteSession(6, [p1, p2], options);
        vote1.CastVote(p1, "FREE_CARD");
        vote1.CastVote(p2, "DOUBLE_MISSION");
        var winner1 = vote1.Resolve(deterministicSeed: 123);

        var vote2 = new ChaosVoteSession(6, [p1, p2], options);
        vote2.CastVote(p1, "FREE_CARD");
        vote2.CastVote(p2, "DOUBLE_MISSION");
        var winner2 = vote2.Resolve(deterministicSeed: 123);

        Assert.Equal(winner1, winner2);
        Assert.Contains(winner1, options);
    }
}