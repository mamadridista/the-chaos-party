import { useCallback, useEffect, useRef, useState } from "react";
import { soundEngine } from "../components/GameSoundEngine";
import type { CinematicRequest, CinematicType } from "../components/VideoCinematicOverlay";
import type { LiveTauntDto, ShowTwistType } from "../types/arcade";
import type { ActiveMiniGameType } from "../types/room";

export interface RouletteOverlayState {
    roundNumber: number;
    totalRounds: number;
    miniGame: ActiveMiniGameType;
    twist: ShowTwistType;
    twistLabel: string;
}

export function useMatchOverlays() {
    const [drawerTab, setDrawerTab] = useState<"none" | "role" | "social">("none");
    const [roleModalOpen, setRoleModalOpen] = useState(false);
    const [rouletteState, setRouletteState] = useState<RouletteOverlayState | null>(null);
    const [cinematic, setCinematic] = useState<CinematicRequest | null>(null);
    const [taunts, setTaunts] = useState<LiveTauntDto[]>([]);

    const cinematicSeqRef = useRef<number>(0);
    const tauntTimersRef = useRef<Set<number>>(new Set());

    const clearTauntTimers = useCallback(() => {
        tauntTimersRef.current.forEach((id) => window.clearTimeout(id));
        tauntTimersRef.current.clear();
    }, []);

    useEffect(() => {
        return () => {
            clearTauntTimers();
        };
    }, [clearTauntTimers]);

    const triggerCinematic = useCallback(
        (type: CinematicType, title: string, subtitle?: string, featuredCharacterId?: string) => {
            cinematicSeqRef.current += 1;
            setCinematic({ id: cinematicSeqRef.current, type, title, subtitle, featuredCharacterId });
        },
        []
    );

    const closeCinematic = useCallback(() => setCinematic(null), []);
    const closeRoulette = useCallback(() => setRouletteState(null), []);

    const pushTaunt = useCallback((taunt: LiveTauntDto) => {
        soundEngine.playClick();
        setTaunts((prev) => [taunt, ...prev].slice(0, 2));
        const timerId = window.setTimeout(() => {
            tauntTimersRef.current.delete(timerId);
            setTaunts((prev) =>
                prev.filter(
                    (x) =>
                        !(
                            x.playerId === taunt.playerId &&
                            x.sentAtUtc === taunt.sentAtUtc &&
                            x.message === taunt.message
                        )
                )
            );
        }, 3000);
        tauntTimersRef.current.add(timerId);
    }, []);

    const resetOverlays = useCallback(() => {
        clearTauntTimers();
        setTaunts([]);
        setRoleModalOpen(false);
        setRouletteState(null);
        setDrawerTab("none");
    }, [clearTauntTimers]);

    return {
        drawerTab,
        setDrawerTab,
        roleModalOpen,
        setRoleModalOpen,
        rouletteState,
        setRouletteState,
        cinematic,
        taunts,
        triggerCinematic,
        closeCinematic,
        closeRoulette,
        pushTaunt,
        resetOverlays,
    };
}