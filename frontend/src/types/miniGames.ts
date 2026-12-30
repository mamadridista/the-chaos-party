import type { MatchPlayerInfoDto } from "./findTheSpy";

export type FakeItPhase = 1 | 2 | 3 | 4 | 5;
// 1=QuestionReveal, 2=FakeSubmission, 3=Voting, 4=QuestionResult, 5=Completed

export interface FakeItOptionDto {
    optionId: string;
    displayText: string;
    isReal: boolean | null;
    authorIds: string[];
    voteCount: number | null;
}

export interface FakeItPublicStateDto {
    matchId: string;
    roomCode: string;
    phase: FakeItPhase;
    currentQuestionIndex: number;
    totalQuestions: number;
    category: string;
    questionText: string;
    revealedCorrectAnswer: string | null;
    notice: string | null;
    players: MatchPlayerInfoDto[];
    submittedPlayerIds: string[];
    votedPlayerIds: string[];
    options: FakeItOptionDto[];
    totalFp: Record<string, number>;
    finalCp: Record<string, number>;
}

export type WhoWouldPhase = 1 | 2 | 3 | 4;
// 1=QuestionReveal, 2=Selection, 3=QuestionResult, 4=Completed

export interface WhoWouldQuestionResultDto {
    questionIndex: number;
    questionText: string;
    voteCounts: Record<string, number>;
    spotlightWinnerIds: string[];
}

export interface WhoWouldPublicStateDto {
    matchId: string;
    roomCode: string;
    phase: WhoWouldPhase;
    currentQuestionIndex: number;
    totalQuestions: number;
    category: string;
    questionText: string;
    players: MatchPlayerInfoDto[];
    votedPlayerIds: string[];
    questionResults: WhoWouldQuestionResultDto[];
    totalWwp: Record<string, number>;
    finalCp: Record<string, number>;
}