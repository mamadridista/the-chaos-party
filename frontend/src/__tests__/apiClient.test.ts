import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
    authFetch,
    clearStoredSession,
    ensureAuthSession,
    getAuthToken,
    handleApiResponse,
    readStoredSession,
} from "../services/apiClient";

function makeJsonResponse(body: unknown, status = 200): Response {
    return new Response(JSON.stringify(body), {
        status,
        headers: { "Content-Type": "application/json" },
    });
}

describe("apiClient", () => {
    beforeEach(() => {
        clearStoredSession();
        localStorage.clear();
        delete (window as unknown as { Telegram?: unknown }).Telegram;
    });

    afterEach(() => {
        vi.restoreAllMocks();
        delete (window as unknown as { Telegram?: unknown }).Telegram;
    });

    it("issues and persists a guest session in localStorage", async () => {
        const fetchMock = vi.spyOn(globalThis, "fetch").mockResolvedValueOnce(
            makeJsonResponse({
                playerId: "p-1",
                displayName: "Mamad",
                token: "tok-1",
                isTelegramVerified: false,
            })
        );

        const session = await ensureAuthSession("Mamad");

        expect(session.playerId).toBe("p-1");
        expect(getAuthToken()).toBe("tok-1");
        expect(readStoredSession()?.displayName).toBe("Mamad");
        expect(fetchMock).toHaveBeenCalledTimes(1);
    });

    it("does not send stale Authorization header when verifying Telegram initData", async () => {
        vi.spyOn(globalThis, "fetch")
            .mockResolvedValueOnce(
                makeJsonResponse({
                    playerId: "guest-1",
                    displayName: "Guest",
                    token: "guest-tok",
                    isTelegramVerified: false,
                })
            )
            .mockResolvedValueOnce(
                makeJsonResponse({
                    playerId: "tg-1",
                    displayName: "Ali",
                    token: "tg-tok",
                    isTelegramVerified: true,
                })
            );

        await ensureAuthSession("Guest");
        const tgSession = await ensureAuthSession("Ali", "auth_date=1700000000&hash=abc");

        expect(tgSession.isTelegramVerified).toBe(true);
        expect(getAuthToken()).toBe("tg-tok");

        const secondCallInit = vi.mocked(globalThis.fetch).mock.calls[1]?.[1];
        const headers = secondCallInit?.headers as Record<string, string>;
        expect(headers.Authorization).toBeUndefined();
    });

    it("does not mint a new guest PlayerId on 401 and returns 401 directly", async () => {
        const fetchMock = vi
            .spyOn(globalThis, "fetch")
            .mockResolvedValueOnce(
                makeJsonResponse({
                    playerId: "guest-original",
                    displayName: "Player",
                    token: "old-tok",
                    isTelegramVerified: false,
                })
            )
            .mockResolvedValueOnce(makeJsonResponse({ error: "نشست منقضی شده است" }, 401));

        const res = await authFetch("/api/rooms/active");

        expect(res.status).toBe(401);
        expect(readStoredSession()?.playerId).toBe("guest-original");
        expect(fetchMock).toHaveBeenCalledTimes(2);
    });

    it("retries once with refreshed Telegram token on 401 when PlayerId matches", async () => {
        (window as unknown as { Telegram?: unknown }).Telegram = {
            WebApp: { initData: "auth_date=1700000000&hash=valid" },
        };

        const fetchMock = vi
            .spyOn(globalThis, "fetch")
            .mockResolvedValueOnce(
                makeJsonResponse({
                    playerId: "tg-1",
                    displayName: "Ali",
                    token: "old-tg-tok",
                    isTelegramVerified: true,
                })
            )
            .mockResolvedValueOnce(makeJsonResponse({ error: "expired" }, 401))
            .mockResolvedValueOnce(
                makeJsonResponse({
                    playerId: "tg-1",
                    displayName: "Ali",
                    token: "new-tg-tok",
                    isTelegramVerified: true,
                })
            )
            .mockResolvedValueOnce(makeJsonResponse({ ok: true }, 200));

        const res = await authFetch("/api/rooms/active");

        expect(res.status).toBe(200);
        expect(getAuthToken()).toBe("new-tg-tok");
        expect(readStoredSession()?.playerId).toBe("tg-1");
        expect(fetchMock).toHaveBeenCalledTimes(4);
    });

    it("handleApiResponse throws server error message on failure", async () => {
        const badRes = makeJsonResponse({ error: "اتاق پر است" }, 400);
        await expect(handleApiResponse(badRes)).rejects.toThrow("اتاق پر است");
    });
});