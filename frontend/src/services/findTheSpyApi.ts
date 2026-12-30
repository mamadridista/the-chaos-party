import { authFetch, handleApiResponse } from "./apiClient";
import type {
  FindTheSpyPrivateInfoDto,
  FindTheSpyPublicStateDto,
} from "../types/findTheSpy";

export const findTheSpyApi = {
  getState(
    matchId: string,
    playerId: string
  ): Promise<{
    publicState: FindTheSpyPublicStateDto;
    privateInfo: FindTheSpyPrivateInfoDto;
  }> {
    return authFetch(
      `/api/matches/${matchId}/find-the-spy/state?playerId=${encodeURIComponent(playerId)}`
    ).then(
      handleApiResponse<{
        publicState: FindTheSpyPublicStateDto;
        privateInfo: FindTheSpyPrivateInfoDto;
      }>
    );
  },

  startClues(matchId: string, expectedPhase?: string): Promise<FindTheSpyPublicStateDto> {
    const qs = expectedPhase ? `?expectedPhase=${encodeURIComponent(expectedPhase)}` : "";
    return authFetch(`/api/matches/${matchId}/find-the-spy/start-clues${qs}`, {
      method: "POST",
    }).then(handleApiResponse<FindTheSpyPublicStateDto>);
  },

  submitClue(matchId: string, playerId: string, clueText: string): Promise<FindTheSpyPublicStateDto> {
    return authFetch(`/api/matches/${matchId}/find-the-spy/clues`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ playerId, clueText }),
    }).then(handleApiResponse<FindTheSpyPublicStateDto>);
  },

  castVote(matchId: string, voterId: string, targetPlayerId: string): Promise<FindTheSpyPublicStateDto> {
    return authFetch(`/api/matches/${matchId}/find-the-spy/vote`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ voterId, targetPlayerId }),
    }).then(handleApiResponse<FindTheSpyPublicStateDto>);
  },

  prepareVote(matchId: string, expectedPhase?: string): Promise<FindTheSpyPublicStateDto> {
    const qs = expectedPhase ? `?expectedPhase=${encodeURIComponent(expectedPhase)}` : "";
    return authFetch(`/api/matches/${matchId}/find-the-spy/prepare-vote${qs}`, {
      method: "POST",
    }).then(handleApiResponse<FindTheSpyPublicStateDto>);
  },

  resolveVote(matchId: string, expectedPhase?: string): Promise<FindTheSpyPublicStateDto> {
    const qs = expectedPhase ? `?expectedPhase=${encodeURIComponent(expectedPhase)}` : "";
    return authFetch(`/api/matches/${matchId}/find-the-spy/resolve-vote${qs}`, {
      method: "POST",
    }).then(handleApiResponse<FindTheSpyPublicStateDto>);
  },

  submitSpyGuess(matchId: string, playerId: string, guess: string): Promise<FindTheSpyPublicStateDto> {
    return authFetch(`/api/matches/${matchId}/find-the-spy/spy-guess`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ playerId, guess }),
    }).then(handleApiResponse<FindTheSpyPublicStateDto>);
  },
};
