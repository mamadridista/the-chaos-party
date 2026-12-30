namespace ChaosParty.Domain.Social;

public enum TemporaryRoleType
{
    Trickster = 1,
    Guardian = 2,
    FortuneTeller = 3,
    Thief = 4
}

public enum MissionType
{
    Public = 1,   // 20 CP
    Social = 2,   // 30 CP
    Secret = 3    // 40 CP
}

public enum MissionStatus
{
    Active = 1,
    Completed = 2,
    Failed = 3,
    Expired = 4
}

public enum PowerCardType
{
    Shield = 1,
    VoteSwap = 2,
    SpyGlass = 3,
    Steal = 4
}