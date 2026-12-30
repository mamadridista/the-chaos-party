import { authFetch, handleApiResponse } from "./apiClient";
import type { FakeItPublicStateDto } from "../types/miniGames";

export const fakeItApi = {
  getState(matchId: string): Promise<FakeItPublicStateDto> {
    return authFetch(`/api/matches/${matchId}/fake-it/state`).then(
      handleApiResponse<FakeItPublicStateDto>
    );
  },

  startSubmission(matchId: string, expectedPhase?: string): Promise<FakeItPublicStateDto> {
    const qs = expectedPhase ? `?expectedPhase=${encodeURIComponent(expectedPhase)}` : "";
    return authFetch(`/api/matches/${matchId}/fake-it/start-submission${qs}`, {
      method: "POST",
    }).then(handleApiResponse<FakeItPublicStateDto>);
  },

  submitFakeAnswer(matchId: string, playerId: string, fakeText: string): Promise<FakeItPublicStateDto> {
    return authFetch(`/api/matches/${matchId}/fake-it/submit`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ playerId, fakeText }),
    }).then(handleApiResponse<FakeItPublicStateDto>);
  },

  startVoting(matchId: string, expectedPhase?: string): Promise<FakeItPublicStateDto> {
    const qs = expectedPhase ? `?expectedPhase=${encodeURIComponent(expectedPhase)}` : "";
    return authFetch(`/api/matches/${matchId}/fake-it/start-voting${qs}`, {
      method: "POST",
    }).then(handleApiResponse<FakeItPublicStateDto>);
  },

  castVote(matchId: string, voterId: string, optionId: string): Promise<FakeItPublicStateDto> {
    return authFetch(`/api/matches/${matchId}/fake-it/vote`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ voterId, optionId }),
    }).then(handleApiResponse<FakeItPublicStateDto>);
  },

  resolveQuestion(matchId: string, expectedPhase?: string): Promise<FakeItPublicStateDto> {
    const qs = expectedPhase ? `?expectedPhase=${encodeURIComponent(expectedPhase)}` : "";
    return authFetch(`/api/matches/${matchId}/fake-it/resolve-question${qs}`, {
      method: "POST",
    }).then(handleApiResponse<FakeItPublicStateDto>);
  },

  next(matchId: string, expectedPhase?: string): Promise<FakeItPublicStateDto> {
    const qs = expectedPhase ? `?expectedPhase=${encodeURIComponent(expectedPhase)}` : "";
    return authFetch(`/api/matches/${matchId}/fake-it/next${qs}`, {
      method: "POST",
    }).then(handleApiResponse<FakeItPublicStateDto>);
  },
};
