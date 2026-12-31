import { authFetch, handleApiResponse } from "./apiClient";
import type { ActiveMiniGameType, RoomDto } from "../types/room";

export const roomApi = {
    async getActiveWaitingRoom(): Promise<RoomDto | null> {
        const res = await authFetch("/api/rooms/active");
        if (res.status === 204 || res.status === 404) return null;
        return handleApiResponse<RoomDto>(res);
    },

    async getRoom(roomId: string): Promise<RoomDto | null> {
        const res = await authFetch(`/api/rooms/${roomId}`);
        if (res.status === 404) return null;
        return handleApiResponse<RoomDto>(res);
    },

    createRoom(hostPlayerId: string, hostDisplayName: string): Promise<RoomDto> {
        return authFetch("/api/rooms", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ hostPlayerId, hostDisplayName }),
        }).then(handleApiResponse<RoomDto>);
    },

    joinRoom(code: string, playerId: string, displayName: string): Promise<RoomDto> {
        return authFetch(
            `/api/rooms/${encodeURIComponent(code.trim().toUpperCase())}/join`,
            {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ playerId, displayName }),
            }
        ).then(handleApiResponse<RoomDto>);
    },

    leaveRoom(roomId: string): Promise<RoomDto> {
        return authFetch(`/api/rooms/${roomId}/leave`, {
            method: "POST",
        }).then(handleApiResponse<RoomDto>);
    },

    returnToLobby(roomId: string): Promise<RoomDto> {
        return authFetch(`/api/rooms/${roomId}/return-to-lobby`, {
            method: "POST",
        }).then(handleApiResponse<RoomDto>);
    },

    setReady(roomId: string, playerId: string, isReady: boolean): Promise<RoomDto> {
        return authFetch(`/api/rooms/${roomId}/ready`, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ playerId, isReady }),
        }).then(handleApiResponse<RoomDto>);
    },

    startRoom(
        roomId: string,
        requestingPlayerId: string,
        miniGame: ActiveMiniGameType = 1,
        isMultiRound = true,
        autoTimersEnabled = true,
        totalRounds = 5
    ): Promise<RoomDto> {
        return authFetch(`/api/rooms/${roomId}/start`, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
                requestingPlayerId,
                miniGame,
                isMultiRound,
                autoTimersEnabled,
                totalRounds,
            }),
        }).then(handleApiResponse<RoomDto>);
    },
};