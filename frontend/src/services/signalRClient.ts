import * as signalR from "@microsoft/signalr";
import { API_BASE_URL, ensureAuthSession, getAuthToken } from "./apiClient";
import type {
    ArcadePrivateStateDto,
    ArcadePublicStateDto,
    ChatMessageDto,
    GrandRevealStateDto,
    LiveTauntDto,
    PermanentRolePrivateDto,
} from "../types/arcade";
import type { MatchOverviewDto, PhaseTimerDto } from "../types/match";
import type { ActiveMiniGameType, RoomDto } from "../types/room";
import type {
    FindTheSpyPrivateInfoDto,
    FindTheSpyPublicStateDto,
} from "../types/findTheSpy";
import type {
    FakeItPublicStateDto,
    WhoWouldPublicStateDto,
} from "../types/miniGames";
import type {
    SocialPrivateStateDto,
    SocialPublicStateDto,
} from "../types/social";

export interface ChaosHubHandlers {
    onRoomUpdated: (room: RoomDto) => void;
    onMatchStarted: (payload: {
        roomId: string;
        roomCode: string;
        matchId: string;
        miniGame: ActiveMiniGameType;
    }) => void;
    onMatchUpdated: (overview: MatchOverviewDto) => void;
    onTimerUpdated: (timer: PhaseTimerDto) => void;
    onFindTheSpyStateUpdated: (state: FindTheSpyPublicStateDto) => void;
    onFindTheSpyPrivateInfo: (info: FindTheSpyPrivateInfoDto) => void;
    onFakeItStateUpdated: (state: FakeItPublicStateDto) => void;
    onWhoWouldStateUpdated: (state: WhoWouldPublicStateDto) => void;
    onArcadePublicStateUpdated: (state: ArcadePublicStateDto) => void;
    onArcadePrivateStateUpdated: (state: ArcadePrivateStateDto) => void;
    onSocialPublicStateUpdated: (state: SocialPublicStateDto) => void;
    onSocialPrivateStateUpdated: (state: SocialPrivateStateDto) => void;
    onRolePrivateStateUpdated: (state: PermanentRolePrivateDto) => void;
    onGrandRevealUpdated: (state: GrandRevealStateDto) => void;
    onLiveTauntReceived: (taunt: LiveTauntDto) => void;
    onChatMessageReceived: (message: ChatMessageDto) => void;
    onReconnected?: () => void;
    onConnectionStateChange?: (
        state: "connected" | "reconnecting" | "disconnected"
    ) => void;
}

export function createChaosHubConnection(handlers: ChaosHubHandlers) {
    const connection = new signalR.HubConnectionBuilder()
        .withUrl(`${API_BASE_URL}/hubs/chaos-party`, {
            accessTokenFactory: async () => {
                const current = getAuthToken();
                if (current) return current;
                try {
                    const refreshed = await ensureAuthSession();
                    return refreshed.token;
                } catch {
                    return "";
                }
            },
        })
        .withAutomaticReconnect({
            nextRetryDelayInMilliseconds: (ctx) => {
                const step = Math.min(ctx.previousRetryCount, 6);
                return Math.min(10000, Math.round(1000 * Math.pow(1.6, step)));
            },
        })
        .build();

    connection.on("RoomUpdated", handlers.onRoomUpdated);
    connection.on("MatchStarted", handlers.onMatchStarted);
    connection.on("MatchUpdated", handlers.onMatchUpdated);
    connection.on("TimerUpdated", handlers.onTimerUpdated);
    connection.on("FindTheSpyStateUpdated", handlers.onFindTheSpyStateUpdated);
    connection.on("FindTheSpyPrivateInfo", handlers.onFindTheSpyPrivateInfo);
    connection.on("FakeItStateUpdated", handlers.onFakeItStateUpdated);
    connection.on("WhoWouldStateUpdated", handlers.onWhoWouldStateUpdated);
    connection.on("ArcadePublicStateUpdated", handlers.onArcadePublicStateUpdated);
    connection.on("ArcadePrivateStateUpdated", handlers.onArcadePrivateStateUpdated);
    connection.on("SocialPublicStateUpdated", handlers.onSocialPublicStateUpdated);
    connection.on("SocialPrivateStateUpdated", handlers.onSocialPrivateStateUpdated);
    connection.on("RolePrivateStateUpdated", handlers.onRolePrivateStateUpdated);
    connection.on("GrandRevealUpdated", handlers.onGrandRevealUpdated);
    connection.on("LiveTauntReceived", handlers.onLiveTauntReceived);
    connection.on("ChatMessageReceived", handlers.onChatMessageReceived);

    connection.onreconnecting(() =>
        handlers.onConnectionStateChange?.("reconnecting")
    );
    connection.onreconnected(() => {
        handlers.onConnectionStateChange?.("connected");
        handlers.onReconnected?.();
    });
    connection.onclose(() =>
        handlers.onConnectionStateChange?.("disconnected")
    );

    return connection;
}