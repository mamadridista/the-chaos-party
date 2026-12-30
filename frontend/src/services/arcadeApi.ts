import { authFetch, handleApiResponse } from "./apiClient";
import type {
  ArcadePrivateStateDto,
  ArcadePublicStateDto,
} from "../types/arcade";

export const arcadeApi = {
  getState(
    matchId: string,
    playerId: string
  ): Promise<{
    publicState: ArcadePublicStateDto;
    privateState: ArcadePrivateStateDto;
  }> {
    return authFetch(
      `/api/matches/${matchId}/arcade/state?playerId=${encodeURIComponent(playerId)}`
    ).then(
      handleApiResponse<{
        publicState: ArcadePublicStateDto;
        privateState: ArcadePrivateStateDto;
      }>
    );
  },

  submitAction(
    matchId: string,
    payload: {
      playerId: string;
      actionType?: string;
      choice?: string;
      targetPlayerId?: string;
      text?: string;
      amount?: number;
      splitMap?: Record<string, number>;
    }
  ): Promise<ArcadePublicStateDto> {
    return authFetch(`/api/matches/${matchId}/arcade/action`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(payload),
    }).then(handleApiResponse<ArcadePublicStateDto>);
  },

  advance(matchId: string, expectedPhase?: string): Promise<ArcadePublicStateDto> {
    const qs = expectedPhase ? `?expectedPhase=${encodeURIComponent(expectedPhase)}` : "";
    return authFetch(`/api/matches/${matchId}/arcade/advance${qs}`, {
      method: "POST",
    }).then(handleApiResponse<ArcadePublicStateDto>);
  },
};
