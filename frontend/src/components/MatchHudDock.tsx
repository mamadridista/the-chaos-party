import { type ReactNode, useEffect, useState } from "react";
import { soundEngine } from "./GameSoundEngine";
import QuickRulesButton from "./QuickRulesButton";
import type { ActiveMiniGameType } from "../types/room";
import "./MatchHudDock.css";

interface MatchHudDockProps {
    drawerTab: "none" | "role" | "social";
    setDrawerTab: React.Dispatch<React.SetStateAction<"none" | "role" | "social">>;
    miniGame: ActiveMiniGameType;
    roleLabel?: string;
    roleUsesRemaining?: number;
    hasRole: boolean;
    hasSocial: boolean;
    roleContent?: ReactNode;
    socialContent?: ReactNode;
    reducedMotion: boolean;
    lowEffects: boolean;
    onToggleReducedMotion: () => void;
    onToggleLowEffects: () => void;
}

export default function MatchHudDock({
    drawerTab,
    setDrawerTab,
    miniGame,
    roleLabel,
    roleUsesRemaining = 0,
    hasRole,
    hasSocial,
    roleContent,
    socialContent,
    reducedMotion,
    lowEffects,
    onToggleReducedMotion,
    onToggleLowEffects,
}: MatchHudDockProps) {
    const [settingsOpen, setSettingsOpen] = useState(false);

    const isSheetOpen = drawerTab !== "none" || settingsOpen;

    const closeAll = () => {
        setDrawerTab("none");
        setSettingsOpen(false);
    };

    useEffect(() => {
        const onKey = (e: KeyboardEvent) => {
            if (e.key === "Escape") closeAll();
        };
        window.addEventListener("keydown", onKey);
        return () => window.removeEventListener("keydown", onKey);
    }, []);

    const openTab = (tab: "role" | "social") => {
        soundEngine.playClick();
        setSettingsOpen(false);
        setDrawerTab((prev) => (prev === tab ? "none" : tab));
    };

    const toggleSettings = () => {
        soundEngine.playClick();
        setDrawerTab("none");
        setSettingsOpen((prev) => !prev);
    };

    const sheetTitle =
        drawerTab === "role"
            ? `🎭 ${roleLabel ?? "نقش و مأموریت"}`
            : drawerTab === "social"
                ? "🤝 اتحاد و کارت‌ها"
                : "⚙️ تنظیمات نمایش";

    return (
        <>
        { isSheetOpen && (
            <div className= "hud-backdrop" onClick = { closeAll } aria-hidden="true" />
      )
}

<div
        className={ `hud-sheet ${isSheetOpen ? "hud-sheet--open" : ""}` }
role = "dialog"
aria-modal="true"
    >
    <div className="hud-sheet__handle" onClick = { closeAll } />
        <div className="hud-sheet__header" >
            <span className="hud-sheet__title" > { sheetTitle } </span>
                <button
type = "button"
className = "hud-sheet__close"
onClick = { closeAll }
aria-label="بستن"
    >
            ✕
</button>
    </div>

    <div className = "hud-sheet__body" >
    { drawerTab === "role" && roleContent}
{ drawerTab === "social" && socialContent }
{
    settingsOpen && (
        <div className="hud-settings" >
            <button
                type="button"
    className = "btn btn-dark"
    onClick = {() => {
        soundEngine.playClick();
        onToggleReducedMotion();
    }
}
              >
{ reducedMotion? "⏸ انیمیشن‌ها: خاموش": "✨ انیمیشن‌ها: روشن" }
    </button>
    <button
type = "button"
className = "btn btn-dark"
onClick = {() => {
    soundEngine.playClick();
    onToggleLowEffects();
}}
              >
{ lowEffects? "🔋 افکت پس‌زمینه: کم": "🎨 افکت پس‌زمینه: کامل" }
    </button>
    </div>
          )}
</div>
    </div>

    <nav className = "hud-dock" aria-label="نوار ابزار بازی" >
    { hasRole && (
            <button
            type="button"
className = {`hud-dock__btn ${drawerTab === "role" ? "hud-dock__btn--active" : ""}`}
onClick = {() => openTab("role")}
          >
    <span className="hud-dock__icon-wrap" >
        <span className="hud-dock__icon" >🎭</span>
{
    roleUsesRemaining > 0 && (
        <span className="hud-dock__badge" > { roleUsesRemaining } </span>
              )
}
</span>
    <span className = "hud-dock__label" > نقش / مأموریت </span>
        </button>
        )}

{
    hasSocial && (
        <button
            type="button"
    className = {`hud-dock__btn ${drawerTab === "social" ? "hud-dock__btn--active" : ""}`
}
onClick = {() => openTab("social")}
          >
    <span className="hud-dock__icon" >🤝</span>
        <span className = "hud-dock__label" > اتحاد / کارت </span>
            </button>
        )}

<div className="hud-dock__rules-wrap" >
    <QuickRulesButton miniGame={ miniGame } />
        <span className = "hud-dock__label" > قوانین </span>
            </div>

            <button
type = "button"
className = {`hud-dock__btn ${settingsOpen ? "hud-dock__btn--active" : ""}`}
onClick = { toggleSettings }
    >
    <span className="hud-dock__icon" >⚙️</span>
        <span className = "hud-dock__label" > تنظیمات </span>
            </button>
            </nav>
            </>
  );
}