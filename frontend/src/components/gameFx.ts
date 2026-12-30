export type FxPreset = "star" | "gold" | "danger" | "success" | "epic" | "victory";

export type FxEvent =
  | { kind: "burst"; x: number; y: number; preset: FxPreset; count?: number }
  | { kind: "flash"; color: string }
  | { kind: "shake"; level: "soft" | "hard" };

export const fxListeners = new Set<(ev: FxEvent) => void>();

export const gameFx = {
  burst(x: number, y: number, preset: FxPreset = "star", count = 14): void {
    for (const fn of fxListeners) fn({ kind: "burst", x, y, preset, count });
  },
  burstCenter(preset: FxPreset = "gold", count = 26): void {
    if (typeof window === "undefined") return;
    this.burst(window.innerWidth * 0.5, window.innerHeight * 0.42, preset, count);
  },
  flash(color = "rgba(255, 255, 255, 0.35)"): void {
    for (const fn of fxListeners) fn({ kind: "flash", color });
  },
  shake(level: "soft" | "hard" = "soft"): void {
    for (const fn of fxListeners) fn({ kind: "shake", level });
  },
};
