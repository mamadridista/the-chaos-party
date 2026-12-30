export type TemporaryRoleType = 1 | 2 | 3 | 4;
// 1=Trickster, 2=Guardian, 3=FortuneTeller, 4=Thief

export type MissionType = 1 | 2 | 3;
// 1=Public, 2=Social, 3=Secret

export type MissionStatus = 1 | 2 | 3 | 4;
// 1=Active, 2=Completed, 3=Failed, 4=Expired

export type PowerCardType = 1 | 2 | 3 | 4;
// 1=Shield, 2=VoteSwap, 3=SpyGlass, 4=Steal

export interface SocialAllianceDto {
    allianceId: string;
    name: string;
    memberIds: string[];
    memberNames: string[];
}

export interface SocialBetrayalDto {
    roundNumber: number;
    betrayerId: string;
    betrayerName: string;
    targetId: string;
    targetName: string;
    rewardCp: number;
}

export interface ChaosVoteOptionDto {
    code: string;
    label: string;
}

export interface ChaosVoteStateDto {
    roundNumber: number;
    isResolved: boolean;
    winningOptionCode: string | null;
    winningOptionLabel: string | null;
    options: ChaosVoteOptionDto[];
    votedPlayerIds: string[];
}

export interface SocialPublicMissionDto {
    playerId: string;
    displayName: string;
    title: string;
    rewardCp: number;
    status: MissionStatus;
}

export interface SocialPublicStateDto {
    matchId: string;
    roomCode: string;
    roundNumber: number;
    isEnabled: boolean;
    missionBonusCp: number;
    alliances: SocialAllianceDto[];
    betrayals: SocialBetrayalDto[];
    publicMissions: SocialPublicMissionDto[];
    shieldedPlayerIds: string[];
    unusedCardCounts: Record<string, number>;
    chaosVote: ChaosVoteStateDto | null;
    eventLog: string[];
}

export interface SocialRoleDto {
    roundNumber: number;
    roleType: TemporaryRoleType;
    roleName: string;
    description: string;
    isAbilityUsed: boolean;
    isExpired: boolean;
}

export interface SocialMissionDto {
    roundNumber: number;
    code: string;
    type: MissionType;
    title: string;
    rewardCp: number;
    status: MissionStatus;
}

export interface SocialCardDto {
    cardId: string;
    cardType: PowerCardType;
    cardName: string;
    description: string;
    acquiredRound: number;
    isUsed: boolean;
    usedInRound: number | null;
}

export interface SocialPrivateStateDto {
    matchId: string;
    playerId: string;
    hasUsedBetrayalInMatch: boolean;
    hasUsedCardThisRound: boolean;
    isJailed: boolean;
    activeRole: SocialRoleDto | null;
    activeMission: SocialMissionDto | null;
    cards: SocialCardDto[];
    privateInsights: string[];
}