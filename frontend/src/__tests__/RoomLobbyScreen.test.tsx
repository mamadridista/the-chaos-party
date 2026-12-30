import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import RoomLobbyScreen from "../components/RoomLobbyScreen";
import type { RoomDto } from "../types/room";

afterEach(() => {
    cleanup();
});

function makeRoom(playerCount: number, readyCount: number): RoomDto {
    const players = Array.from({ length: playerCount }, (_, idx) => ({
        playerId: `p-${idx + 1}`,
        displayName: `Player ${idx + 1}`,
        isHost: idx === 0,
        status: idx < readyCount ? 2 : 1,
    }));

    return {
        id: "room-1",
        code: "ABC123",
        hostPlayerId: "p-1",
        status: 1,
        players,
    } as unknown as RoomDto;
}

function baseProps() {
    return {
        playerId: "p-1",
        isHost: true,
        connState: "connected" as const,
        loading: false,
        error: null,
        isMultiRoundMode: true,
        onMultiRoundChange: vi.fn(),
        totalRounds: 4,
        onTotalRoundsChange: vi.fn(),
        autoTimersEnabled: true,
        onAutoTimersChange: vi.fn(),
        selectedMiniGame: 4 as const,
        onSelectedMiniGameChange: vi.fn(),
        onToggleReady: vi.fn(),
        onStartMatch: vi.fn(),
        onLeaveRoom: vi.fn(),
        onManualReconnect: vi.fn(),
    };
}

describe("RoomLobbyScreen", () => {
    it("disables start button and shows reason when fewer than 4 players", () => {
        const props = baseProps();
        render(<RoomLobbyScreen { ...props } room = { makeRoom(3, 3) } />);

        const startBtn = screen.getByRole("button", { name: /شروع مسابقه/ }) as HTMLButtonElement;
        expect(startBtn.disabled).toBe(true);
        expect(screen.getByText(/حداقل 4 بازیکن لازم است/)).toBeTruthy();
    });

    it("enables start button when 4 players are ready and connected", () => {
        const props = baseProps();
        render(<RoomLobbyScreen { ...props } room = { makeRoom(4, 4) } />);

        const startBtn = screen.getByRole("button", { name: /شروع مسابقه/ }) as HTMLButtonElement;
        expect(startBtn.disabled).toBe(false);
        fireEvent.click(startBtn);
        expect(props.onStartMatch).toHaveBeenCalledTimes(1);
    });

    it("blocks start and shows reconnect button when disconnected", () => {
        const props = baseProps();
        render(<RoomLobbyScreen { ...props } connState = "disconnected" room = { makeRoom(4, 4) } />);

        const startBtn = screen.getByRole("button", { name: /شروع مسابقه/ }) as HTMLButtonElement;
        expect(startBtn.disabled).toBe(true);
        expect(screen.getByText(/اتصال به سرور برقرار نیست/)).toBeTruthy();

        const reconnectBtn = screen.getByRole("button", { name: /اتصال مجدد به سرور/ });
        fireEvent.click(reconnectBtn);
        expect(props.onManualReconnect).toHaveBeenCalledTimes(1);
    });

    it("shows waiting status for non-host players and hides host start button", () => {
        const props = baseProps();
        render(
            <RoomLobbyScreen
        { ...props }
        playerId = "p-2"
        isHost = { false}
        room = { makeRoom(4, 4) }
            />
    );

        expect(screen.queryByRole("button", { name: /شروع مسابقه/ })).toBeNull();
        expect(screen.getByText(/منتظر شروع توسط میزبان/)).toBeTruthy();
    });

    it("renders error message when error prop is provided", () => {
        const props = baseProps();
        render(<RoomLobbyScreen { ...props } error = "خطای تست اتاق" room = { makeRoom(4, 4) } />);

        expect(screen.getByText("خطای تست اتاق")).toBeTruthy();
    });
});