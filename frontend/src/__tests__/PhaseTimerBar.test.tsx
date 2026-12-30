import { afterEach, describe, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";

vi.mock("../components/GameSoundEngine", () => ({
    soundEngine: {
        isMuted: () => false,
        setMuted: vi.fn(),
        playClick: vi.fn(),
        playTick: vi.fn(),
    },
}));

import PhaseTimerBar from "../components/PhaseTimerBar";
import type { PhaseTimerDto } from "../types/match";

function makeTimer(overrides: Partial<PhaseTimerDto> = {}): PhaseTimerDto {
    const now = new Date();
    const deadline = new Date(now.getTime() + 45_000);
    return {
        matchId: "m-1",
        roomCode: "ROOM01",
        isEnabled: true,
        deadlineUtc: deadline.toISOString(),
        durationSeconds: 80,
        label: "بحث و رأی‌گیری",
        serverUtcNow: now.toISOString(),
        ...overrides,
    };
}

describe("PhaseTimerBar", () => {
    afterEach(() => {
        cleanup();
    });

    it("renders remaining seconds synchronized with serverUtcNow", () => {
        render(
            <PhaseTimerBar
        matchId="m-1"
        playerId = "p-1"
        timer = { makeTimer() }
        isHost = { true}
        isPaused = { false}
        connState = "connected"
        isChatAllowed = { true}
        unreadChatCount = { 3}
        onOpenChat = { vi.fn() }
        onToggleTimers = { vi.fn() }
            />
    );

        expect(screen.getByText(/⏱ 45s/)).toBeTruthy();
        expect(screen.getByText("3")).toBeTruthy();
    });

    it("displays paused state and hides host timer toggle when paused", () => {
        render(
            <PhaseTimerBar
        matchId="m-1"
        playerId = "p-1"
        timer = { makeTimer() }
        isHost = { true}
        isPaused = { true}
        connState = "connected"
        isChatAllowed = { false}
        unreadChatCount = { 0}
        onOpenChat = { vi.fn() }
        onToggleTimers = { vi.fn() }
            />
    );

        expect(screen.getByText("⏸ متوقف")).toBeTruthy();
        expect(screen.queryByTitle("توقف تایمر")).toBeNull();
    });

    it("shows manual reconnect button when disconnected and invokes callback", () => {
        const onManualReconnect = vi.fn();

        render(
            <PhaseTimerBar
        matchId="m-1"
        playerId = "p-1"
        timer = { makeTimer() }
        isHost = { false}
        isPaused = { false}
        connState = "disconnected"
        isChatAllowed = { true}
        unreadChatCount = { 0}
        onOpenChat = { vi.fn() }
        onToggleTimers = { vi.fn() }
        onManualReconnect = { onManualReconnect }
            />
    );

        const btn = screen.getByRole("button", { name: /وصل شو/ });
        fireEvent.click(btn);
        expect(onManualReconnect).toHaveBeenCalledTimes(1);
    });
});