export type FindTheSpyPhase = 1 | 2 | 3 | 4 | 5 | 6 | 7;
// 1=RoleReveal, 2=ClueSubmission, 3=DiscussionAndVoting, 4=VotePreparation, 5=RunoffVoting, 6=SpyGuess, 7=Completed

export type FindTheSpyOutcome = 0 | 1 | 2;
// 0=None, 1=CitizensWin, 2=SpyWin

export interface MatchPlayerInfoDto {
    playerId: string;
    displayName: string;
}

export interface FindTheSpyClue {
    clueRound: number;
    playerId: string;
    text: string | null;
    isNoResponse: boolean;
}

export interface FindTheSpyPrivateInfoDto {
    matchId: string;
    playerId: string;
    isSpy: boolean;
    category: string;
    secretWord: string | null;
}

export interface FindTheSpyPublicStateDto {
    matchId: string;
    roomCode: string;
    phase: FindTheSpyPhase;
    outcome: FindTheSpyOutcome;
    category: string;
    currentClueRound: number;
    currentTurnPlayerId: string | null;
    players: MatchPlayerInfoDto[];
    clues: FindTheSpyClue[];
    runoffCandidates: string[];
    accusedPlayerId: string | null;
    spyGuessText: string | null;
    revealedSpyPlayerId: string | null;
    revealedSecretWord: string | null;
    cpRewards: Record<string, number>;
}