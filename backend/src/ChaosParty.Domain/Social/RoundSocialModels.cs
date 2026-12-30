using ChaosParty.Domain.Exceptions;

namespace ChaosParty.Domain.Social;

public sealed class PlayerTemporaryRole
{
    public int RoundNumber { get; }
    public Guid PlayerId { get; }
    public TemporaryRoleType RoleType { get; }
    public bool IsAbilityUsed { get; private set; }
    public bool IsExpired { get; private set; }

    public PlayerTemporaryRole(int roundNumber, Guid playerId, TemporaryRoleType roleType)
    {
        RoundNumber = roundNumber;
        PlayerId = playerId;
        RoleType = roleType;
    }

    public void MarkAbilityUsed()
    {
        if (IsExpired)
            throw new DomainException("Temporary role has expired.");

        if (IsAbilityUsed)
            throw new DomainException("Role ability has already been used.");

        IsAbilityUsed = true;
    }

    public void Expire() => IsExpired = true;
}

public sealed class PlayerMission
{
    public int RoundNumber { get; }
    public Guid PlayerId { get; }
    public string Code { get; }
    public MissionType Type { get; }
    public decimal RewardCp { get; }
    public MissionStatus Status { get; private set; }

    public PlayerMission(int roundNumber, Guid playerId, string code, MissionType type)
    {
        RoundNumber = roundNumber;
        PlayerId = playerId;
        Code = code;
        Type = type;
        RewardCp = type switch
        {
            MissionType.Public => 20m,
            MissionType.Social => 30m,
            MissionType.Secret => 40m,
            _ => throw new DomainException("Invalid mission type.")
        };
        Status = MissionStatus.Active;
    }

    public void Complete()
    {
        if (Status != MissionStatus.Active)
            throw new DomainException("Only an active mission can be completed.");

        Status = MissionStatus.Completed;
    }

    public void Fail()
    {
        if (Status == MissionStatus.Active)
            Status = MissionStatus.Failed;
    }

    public void Expire()
    {
        if (Status == MissionStatus.Active)
            Status = MissionStatus.Expired;
    }
}

public sealed class RoundAlliance
{
    public Guid Id { get; }
    public int RoundNumber { get; }
    public string Name { get; }
    public IReadOnlyList<Guid> MemberIds { get; }

    public RoundAlliance(int roundNumber, string name, IReadOnlyList<Guid> memberIds)
    {
        if (memberIds.Count is < 2 or > 3)
            throw new DomainException("An alliance must have 2 or 3 members.");

        Id = Guid.NewGuid();
        RoundNumber = roundNumber;
        Name = name;
        MemberIds = memberIds;
    }
}

public sealed record BetrayalRecord(
    int RoundNumber,
    Guid AllianceId,
    Guid BetrayerId,
    Guid TargetId,
    decimal RewardCp);

public sealed class PlayerCard
{
    public Guid CardId { get; }
    public Guid PlayerId { get; }
    public PowerCardType CardType { get; }
    public int AcquiredRound { get; }
    public int? UsedInRound { get; private set; }
    public bool IsUsed => UsedInRound.HasValue;

    public PlayerCard(Guid playerId, PowerCardType cardType, int acquiredRound)
    {
        CardId = Guid.NewGuid();
        PlayerId = playerId;
        CardType = cardType;
        AcquiredRound = acquiredRound;
    }

    public void MarkUsed(int roundNumber)
    {
        if (IsUsed)
            throw new DomainException("Card has already been used.");

        UsedInRound = roundNumber;
    }
}