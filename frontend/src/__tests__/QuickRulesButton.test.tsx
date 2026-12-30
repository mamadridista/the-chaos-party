import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import QuickRulesButton from "../components/QuickRulesButton";

afterEach(() => {
    cleanup();
});

describe("QuickRulesButton", () => {
    it("opens and closes the just-in-time rules dialog", () => {
        render(<QuickRulesButton miniGame={ 1} />);

        const trigger = screen.getByRole("button", { name: /راهنمای سریع این بازی/ });
        fireEvent.click(trigger);

        expect(screen.getByRole("dialog")).toBeTruthy();

        fireEvent.keyDown(window, { key: "Escape" });
        expect(screen.queryByRole("dialog")).toBeNull();
    });
});