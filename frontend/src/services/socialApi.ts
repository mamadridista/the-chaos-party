import { authFetch, handleApiResponse } from "./apiClient";
import type {
  SocialPrivateStateDto,
  SocialPublicStateDto,
} from "../types/social";

export const socialApi = {
  getState(
    matchId: string,
    playerId: string
  ): Promise<{
    publicState: SocialPublicStateDto;
    privateState: SocialPrivateStateDto;
  }> {
    return authFetch(
      `/api/matches/${matchId}/social/state?playerId=${encodeURIComponent(playerId)}`
    ).then(
      handleApiResponse<{
        publicState: SocialPublicStateDto;
        privateState: SocialPrivateStateDto;
      }>
    );
  },

  useRole(matchId: string, playerId: string): Promise<SocialPublicStateDto> {
    return authFetch(`/api/matches/${matchId}/social/role/use`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ playerId }),
    }).then(handleApiResponse<SocialPublicStateDto>);
  },

  completeMission(matchId: string, playerId: string): Promise<SocialPublicStateDto> {
    return authFetch(`/api/matches/${matchId}/social/mission/complete`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ playerId }),
    }).then(handleApiResponse<SocialPublicStateDto>);
  },

  betray(matchId: string, betrayerId: string, targetId: string): Promise<SocialPublicStateDto> {
    return authFetch(`/api/matches/${matchId}/social/betray`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ betrayerId, targetId }),
    }).then(handleApiResponse<SocialPublicStateDto>);
  },

  useCard(
    matchId: string,
    playerId: string,
    cardId: string,
    targetPlayerId?: string
  ): Promise<SocialPublicStateDto> {
    return authFetch(`/api/matches/${matchId}/social/cards/use`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ playerId, cardId, targetPlayerId }),
    }).then(handleApiResponse<SocialPublicStateDto>);
  },

  castChaosVote(matchId: string, voterId: string, optionCode: string): Promise<SocialPublicStateDto> {
    return authFetch(`/api/matches/${matchId}/social/chaos-vote/cast`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ voterId, optionCode }),
    }).then(handleApiResponse<SocialPublicStateDto>);
  },

  resolveChaosVote(matchId: string): Promise<SocialPublicStateDto> {
    return authFetch(`/api/matches/${matchId}/social/chaos-vote/resolve`, {
      method: "POST",
    }).then(handleApiResponse<SocialPublicStateDto>);
  },
};
