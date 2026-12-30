import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { clearStoredSession } from "../services/apiClient";

const registeredEvents = new Map<string, (...args: unknown[]) => void>();
let capturedUrl = "";
let capturedOptions: { accessTokenFactory?: () => Promise<string> | string } = {};
let reconnectingCb: (() => void) | undefined;
let reconnectedCb: (() => void) | undefined;
let closeCb: (() => void) | undefined;

vi.mock("@microsoft/signalr", () => {
    class FakeHubConnectionBuilder {
        withUrl(url: string, options: { accessTokenFactory?: () => Promise<string> | string }) {
            capturedUrl = url;
            capturedOptions = options;
            return this;
        }
        withAutomaticReconnect() {
            return this;
        }
        build() {
            return {
                on(event: string, cb: (...args: unknown[]) => void) {
                    registeredEvents.set(event, cb);
                },
                onreconnecting(cb: () => void) {
                    reconnectingCb = cb;
                },
                onreconnected(cb: () => void) {
                    reconnectedCb = cb;
                },
                onclose(cb: () => void) {
                    closeCb = cb;
                },
            };
        }
    }
    return { HubConnectionBuilder: FakeHubConnectionBuilder };
});

import { createChaosHubConnection } from "../services/signalRClient";

describe("signalRClient", () => {
    beforeEach(() => {
        registeredEvents.clear();
        capturedUrl = "";
        capturedOptions = {};
        reconnectingCb = undefined;
        reconnectedCb = undefined;
        closeCb = undefined;
        clearStoredSession();
        localStorage.clear();
    });

    afterEach(() => {
        vi.restoreAllMocks();
    });

    it("wires hub URL, event handlers, and connection lifecycle callbacks", async () => {
        const states: string[] = [];
        const onReconnected = vi.fn();

        createChaosHubConnection({
            onRoomUpdated: vi.fn(),
            onMatchStarted: vi.fn(),
            onMatchUpdated: vi.fn(),
            onTimerUpdated: vi.fn(),
            onFindTheSpyStateUpdated: vi.fn(),
            onFindTheSpyPrivateInfo: vi.fn(),
            onFakeItStateUpdated: vi.fn(),
            onWhoWouldStateUpdated: vi.fn(),
            onArcadePublicStateUpdated: vi.fn(),
            onArcadePrivateStateUpdated: vi.fn(),
            onSocialPublicStateUpdated: vi.fn(),
            onSocialPrivateStateUpdated: vi.fn(),
            onRolePrivateStateUpdated: vi.fn(),
            onGrandRevealUpdated: vi.fn(),
            onLiveTauntReceived: vi.fn(),
            onChatMessageReceived: vi.fn(),
            onReconnected,
            onConnectionStateChange: (s) => states.push(s),
        });

        expect(capturedUrl).toMatch(/\/hubs\/chaos-party$/);
        expect(registeredEvents.has("RoomUpdated")).toBe(true);
        expect(registeredEvents.has("MatchStarted")).toBe(true);
        expect(registeredEvents.has("TimerUpdated")).toBe(true);
        expect(registeredEvents.has("ChatMessageReceived")).toBe(true);

        reconnectingCb?.();
        reconnectedCb?.();
        closeCb?.();

        expect(states).toEqual(["reconnecting", "connected", "disconnected"]);
        expect(onReconnected).toHaveBeenCalledTimes(1);
    });

    it("accessTokenFactory fetches a fresh session token when storage is empty", async () => {
        vi.spyOn(globalThis, "fetch").mockResolvedValueOnce(
            new Response(
                JSON.stringify({
                    playerId: "p-9",
                    displayName: "Player",
                    token: "fresh-hub-token",
                    isTelegramVerified: false,
                }),
                { status: 200, headers: { "Content-Type": "application/json" } }
            )
        );

        createChaosHubConnection({
            onRoomUpdated: vi.fn(),
            onMatchStarted: vi.fn(),
            onMatchUpdated: vi.fn(),
            onTimerUpdated: vi.fn(),
            onFindTheSpyStateUpdated: vi.fn(),
            onFindTheSpyPrivateInfo: vi.fn(),
            onFakeItStateUpdated: vi.fn(),
            onWhoWouldStateUpdated: vi.fn(),
            onArcadePublicStateUpdated: vi.fn(),
            onArcadePrivateStateUpdated: vi.fn(),
            onSocialPublicStateUpdated: vi.fn(),
            onSocialPrivateStateUpdated: vi.fn(),
            onRolePrivateStateUpdated: vi.fn(),
            onGrandRevealUpdated: vi.fn(),
            onLiveTauntReceived: vi.fn(),
            onChatMessageReceived: vi.fn(),
        });

        const token = await capturedOptions.accessTokenFactory?.();
        expect(token).toBe("fresh-hub-token");
    });
});