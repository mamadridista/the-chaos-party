import { API_BASE_URL, authFetch, getAuthToken, handleApiResponse } from "./apiClient";
import type {
    ChatMessageDto,
    GrandRevealStateDto,
    LiveTauntDto,
    PermanentCharacterRole,
    PermanentRolePrivateDto,
} from "../types/arcade";
import type {
    MatchOverviewDto,
    MatchReconnectSnapshotDto,
    PhaseTimerDto,
} from "../types/match";

export const matchApi = {
    async getActiveForPlayer(playerId: string): Promise<MatchReconnectSnapshotDto | null> {
        const res = await authFetch(
            `/api/matches/active?playerId=${encodeURIComponent(playerId)}`
        );
        if (res.status === 204) return null;
        return handleApiResponse<MatchReconnectSnapshotDto>(res);
    },

    getOverview(matchId: string): Promise<MatchOverviewDto> {
        return authFetch(`/api/matches/${encodeURIComponent(matchId)}`).then(
            handleApiResponse<MatchOverviewDto>
        );
    },

    advanceToNextRound(matchId: string, expectedRound?: number): Promise<MatchOverviewDto> {
        const qs = expectedRound !== undefined ? `?expectedRound=${expectedRound}` : "";
        return authFetch(`/api/matches/${encodeURIComponent(matchId)}/next-round${qs}`, {
            method: "POST",
        }).then(handleApiResponse<MatchOverviewDto>);
    },

    toggleTimers(matchId: string, enabled: boolean): Promise<PhaseTimerDto> {
        return authFetch(`/api/matches/${encodeURIComponent(matchId)}/timer/toggle`, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ enabled }),
        }).then(handleApiResponse<PhaseTimerDto>);
    },

    reconnect(matchId: string, playerId: string): Promise<MatchReconnectSnapshotDto> {
        return authFetch(
            `/api/matches/${encodeURIComponent(matchId)}/reconnect?playerId=${encodeURIComponent(playerId)}`,
            { method: "POST" }
        ).then(handleApiResponse<MatchReconnectSnapshotDto>);
    },

    disconnectBeacon(matchId: string, playerId: string): void {
        const token = getAuthToken();
        if (!token) return;
        const url = `${API_BASE_URL}/api/matches/${encodeURIComponent(matchId)}/disconnect?playerId=${encodeURIComponent(playerId)}&force=false`;
        fetch(url, {
            method: "POST",
            headers: { Authorization: `Bearer ${token}` },
            keepalive: true,
        }).catch(() => {
            // هنگام بسته شدن تب ممکن است شبکه از قبل قطع شده باشد
        });
    },

    getPermanentRole(matchId: string, playerId: string): Promise<PermanentRolePrivateDto> {
        return authFetch(
            `/api/matches/${encodeURIComponent(matchId)}/role?playerId=${encodeURIComponent(playerId)}`
        ).then(handleApiResponse<PermanentRolePrivateDto>);
    },

    usePermanentRolePower(
        matchId: string,
        playerId: string,
        targetPlayerId?: string
    ): Promise<PermanentRolePrivateDto> {
        return authFetch(`/api/matches/${encodeURIComponent(matchId)}/role/use`, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ playerId, targetPlayerId: targetPlayerId ?? null }),
        }).then(handleApiResponse<PermanentRolePrivateDto>);
    },

    submitRoleGuesses(
        matchId: string,
        playerId: string,
        guesses: Record<string, PermanentCharacterRole>
    ): Promise<GrandRevealStateDto> {
        return authFetch(`/api/matches/${encodeURIComponent(matchId)}/reveal/guess`, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ playerId, guesses }),
        }).then(handleApiResponse<GrandRevealStateDto>);
    },

    finalizeGrandReveal(matchId: string): Promise<GrandRevealStateDto> {
        return authFetch(`/api/matches/${encodeURIComponent(matchId)}/reveal/finalize`, {
            method: "POST",
        }).then(handleApiResponse<GrandRevealStateDto>);
    },

    sendTaunt(matchId: string, playerId: string, message: string): Promise<LiveTauntDto> {
        return authFetch(`/api/matches/${encodeURIComponent(matchId)}/taunt`, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ playerId, message }),
        }).then(handleApiResponse<LiveTauntDto>);
    },

    sendChat(
        matchId: string,
        playerId: string,
        text: string,
        channel: "room" | "table" = "room"
    ): Promise<ChatMessageDto> {
        return authFetch(`/api/matches/${encodeURIComponent(matchId)}/chat`, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ playerId, text, channel }),
        }).then(handleApiResponse<ChatMessageDto>);
    },
};