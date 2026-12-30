import { authFetch, handleApiResponse } from "./apiClient";
import type { WhoWouldPublicStateDto } from "../types/miniGames";

export const whoWouldApi = {
  getState(matchId: string): Promise<WhoWouldPublicStateDto> {
    return authFetch(`/api/matches/${matchId}/who-would/state`).then(
      handleApiResponse<WhoWouldPublicStateDto>
    );
  },

  startSelection(matchId: string, expectedPhase?: string): Promise<WhoWouldPublicStateDto> {
    const qs = expectedPhase ? `?expectedPhase=${encodeURIComponent(expectedPhase)}` : "";
    return authFetch(`/api/matches/${matchId}/who-would/start-selection${qs}`, {
      method: "POST",
    }).then(handleApiResponse<WhoWouldPublicStateDto>);
  },

  submitSelection(matchId: string, voterId: string, targetPlayerId: string): Promise<WhoWouldPublicStateDto> {
    return authFetch(`/api/matches/${matchId}/who-would/select`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ voterId, targetPlayerId }),
    }).then(handleApiResponse<WhoWouldPublicStateDto>);
  },

  resolveQuestion(matchId: string, expectedPhase?: string): Promise<WhoWouldPublicStateDto> {
    const qs = expectedPhase ? `?expectedPhase=${encodeURIComponent(expectedPhase)}` : "";
    return authFetch(`/api/matches/${matchId}/who-would/resolve-question${qs}`, {
      method: "POST",
    }).then(handleApiResponse<WhoWouldPublicStateDto>);
  },

  next(matchId: string, expectedPhase?: string): Promise<WhoWouldPublicStateDto> {
    const qs = expectedPhase ? `?expectedPhase=${encodeURIComponent(expectedPhase)}` : "";
    return authFetch(`/api/matches/${matchId}/who-would/next${qs}`, {
      method: "POST",
    }).then(handleApiResponse<WhoWouldPublicStateDto>);
  },
};
