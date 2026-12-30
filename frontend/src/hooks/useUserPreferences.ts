import { useCallback, useEffect, useState } from "react";

const PREFS_KEY = "chaos_party_ui_prefs_v1";

export interface UserPreferences {
    reducedMotion: boolean;
    lowEffects: boolean;
}

function readInitialPrefs(): UserPreferences {
    const systemReduced =
        typeof window !== "undefined" &&
        typeof window.matchMedia === "function" &&
        window.matchMedia("(prefers-reduced-motion: reduce)").matches;

    try {
        const raw = localStorage.getItem(PREFS_KEY);
        if (!raw) {
            return { reducedMotion: systemReduced, lowEffects: systemReduced };
        }
        const parsed = JSON.parse(raw) as Partial<UserPreferences>;
        return {
            reducedMotion: typeof parsed.reducedMotion === "boolean" ? parsed.reducedMotion : systemReduced,
            lowEffects: typeof parsed.lowEffects === "boolean" ? parsed.lowEffects : systemReduced,
        };
    } catch {
        return { reducedMotion: systemReduced, lowEffects: systemReduced };
    }
}

export function useUserPreferences() {
    const [prefs, setPrefs] = useState<UserPreferences>(readInitialPrefs);

    useEffect(() => {
        try {
            localStorage.setItem(PREFS_KEY, JSON.stringify(prefs));
        } catch {
            // ignore storage restrictions
        }

        if (typeof document !== "undefined") {
            document.documentElement.dataset.reducedMotion = prefs.reducedMotion ? "true" : "false";
            document.documentElement.dataset.lowEffects = prefs.lowEffects ? "true" : "false";
        }
    }, [prefs]);

    const toggleReducedMotion = useCallback(() => {
        setPrefs((prev) => ({ ...prev, reducedMotion: !prev.reducedMotion }));
    }, []);

    const toggleLowEffects = useCallback(() => {
        setPrefs((prev) => ({ ...prev, lowEffects: !prev.lowEffects }));
    }, []);

    return {
        prefs,
        toggleReducedMotion,
        toggleLowEffects,
    };
}