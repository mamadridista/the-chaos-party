using ChaosParty.Domain.Exceptions;

namespace ChaosParty.Domain.Social;

public sealed class SocialMatchEngine
{
    public const int MaxHandSize = 2;
    public const decimal BetrayalRewardCp = 30m;

    private readonly List<PlayerTemporaryRole> _roles = [];
    private readonly List<PlayerMission> _missions = [];
    private readonly List<RoundAlliance> _alliances = [];
    private readonly List<BetrayalRecord> _betrayals = [];
    private readonly List<PlayerCard> _cards = [];

    public IReadOnlyCollection<PlayerTemporaryRole> Roles => _roles.AsReadOnly();
    public IReadOnlyCollection<PlayerMission> Missions => _missions.AsReadOnly();
    public IReadOnlyCollection<RoundAlliance> Alliances => _alliances.AsReadOnly();
    public IReadOnlyCollection<BetrayalRecord> Betrayals => _betrayals.AsReadOnly();
    public IReadOnlyCollection<PlayerCard> Cards => _cards.AsReadOnly();

    public PlayerTemporaryRole AssignTemporaryRole(int roundNumber, Guid playerId, TemporaryRoleType roleType)
    {
        if (_roles.Any(r => r.RoundNumber == roundNumber && r.PlayerId == playerId && !r.IsExpired))
            throw new DomainException("Player already has an active temporary role this round.");

        var role = new PlayerTemporaryRole(roundNumber, playerId, roleType);
        _roles.Add(role);
        return role;
    }

    public void ExpireRoundRolesAndMissions(int roundNumber)
    {
        foreach (var role in _roles.Where(r => r.RoundNumber == roundNumber))
            role.Expire();

        foreach (var mission in _missions.Where(m => m.RoundNumber == roundNumber))
            mission.Expire();
    }

    public PlayerMission AssignMission(int roundNumber, Guid playerId, string code, MissionType type)
    {
        if (_missions.Any(m => m.RoundNumber == roundNumber && m.PlayerId == playerId))
            throw new DomainException("Player can have at most one mission per round.");

        var mission = new PlayerMission(roundNumber, playerId, code, type);
        _missions.Add(mission);
        return mission;
    }

    public IReadOnlyList<RoundAlliance> CreateRoundAlliances(
        int roundNumber,
        IReadOnlyDictionary<Guid, decimal> activePlayerCp)
    {
        var created = AutomaticAllianceBuilder.BuildBalancedAlliances(roundNumber, activePlayerCp);
        _alliances.AddRange(created);
        return created;
    }

    public BetrayalRecord ExecuteBetrayal(int roundNumber, Guid betrayerId, Guid targetId)
    {
        if (_betrayals.Any(b => b.BetrayerId == betrayerId))
            throw new DomainException("Player has already used their one formal betrayal in this match.");

        var alliance = _alliances.FirstOrDefault(a =>
            a.RoundNumber == roundNumber &&
            a.MemberIds.Contains(betrayerId) &&
            a.MemberIds.Contains(targetId))
            ?? throw new DomainException("Betrayal target must be in the same active alliance.");

        if (betrayerId == targetId)
            throw new DomainException("Player cannot betray themselves.");

        var record = new BetrayalRecord(roundNumber, alliance.Id, betrayerId, targetId, BetrayalRewardCp);
        _betrayals.Add(record);
        return record;
    }

    public PlayerCard GrantCard(Guid playerId, PowerCardType cardType, int roundNumber)
    {
        var activeCardsCount = _cards.Count(c => c.PlayerId == playerId && !c.IsUsed);
        if (activeCardsCount >= MaxHandSize)
            throw new DomainException($"Player cannot hold more than {MaxHandSize} cards.");

        var card = new PlayerCard(playerId, cardType, roundNumber);
        _cards.Add(card);
        return card;
    }

    public void UseCard(Guid playerId, Guid cardId, int roundNumber, bool isPlayerJailed)
    {
        if (isPlayerJailed)
            throw new DomainException("Jailed players cannot use power cards.");

        if (_cards.Any(c => c.PlayerId == playerId && c.UsedInRound == roundNumber))
            throw new DomainException("Player can use at most one card per round.");

        var card = _cards.FirstOrDefault(c => c.CardId == cardId && c.PlayerId == playerId)
            ?? throw new DomainException("Card not found for this player.");

        card.MarkUsed(roundNumber);
    }
}