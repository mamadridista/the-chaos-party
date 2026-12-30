import { useEffect, useRef, useState } from "react";
import { CartoonAvatar } from "./CartoonAvatars";
import type { AvatarMood } from "./characterCatalog";
import { soundEngine } from "./GameSoundEngine";
import { matchApi } from "../services/matchApi";
import type { PhaseTimerDto } from "../types/match";

const QUICK_REACTIONS = ["😂", "🤝", "🗡️", "😇", "🔥", "👀"];

interface Props {
    matchId: string;
    playerId: string;
    characterKey?: string;
    timer: PhaseTimerDto | null;
    isHost: boolean;
    isPaused: boolean;
    connState: "connected" | "reconnecting" | "disconnected";
    isChatAllowed: boolean;
    unreadChatCount: number;
    onOpenChat: () => void;
    onToggleTimers: (enabled: boolean) => void;
    onOpenRoleModal?: () => void;
    onManualReconnect?: () => void;
}

export default function PhaseTimerBar({
    matchId,
    playerId,
    characterKey,
    timer,
    isHost,
    isPaused,
    connState,
    isChatAllowed,
    unreadChatCount,
    onOpenChat,
    onToggleTimers,
    onOpenRoleModal,
    onManualReconnect,
}: Props) {
    const [remainingSeconds, setRemainingSeconds] = useState<number | null>(null);
    const [muted, setMuted] = useState(() => soundEngine.isMuted());
    const [reactOpen, setReactOpen] = useState(false);
    const [cooldown, setCooldown] = useState(false);
    const lastBeepRef = useRef<number | null>(null);

    const deadlineUtc = timer?.deadlineUtc ?? null;
    const serverUtcNow = timer?.serverUtcNow ?? null;
    const isEnabled = timer?.isEnabled ?? false;

    useEffect(() => {
        if (!deadlineUtc || !serverUtcNow || !isEnabled || isPaused) {
            setRemainingSeconds(null);
            lastBeepRef.current = null;
            return;
        }

        const offsetMs = Date.parse(serverUtcNow) - Date.now();
        const deadlineMs = Date.parse(deadlineUtc);

        const tick = () => {
            const serverNow = Date.now() + offsetMs;
            const diff = Math.max(0, Math.ceil((deadlineMs - serverNow) / 1000));
            setRemainingSeconds(diff);
            if (diff > 0 && diff <= 5 && lastBeepRef.current !== diff) {
                lastBeepRef.current = diff;
                soundEngine.playTick(true);
            }
        };

        tick();
        const id = window.setInterval(tick, 250);
        return () => window.clearInterval(id);
    }, [deadlineUtc, serverUtcNow, isEnabled, isPaused]);

    useEffect(() => {
        if (!isChatAllowed) setReactOpen(false);
    }, [isChatAllowed]);

    if (!timer) return null;

    const isUrgent = remainingSeconds !== null && remainingSeconds <= 10;
    const duration = timer.durationSeconds ?? 1;
    const progressPct =
        remainingSeconds !== null
            ? Math.max(0, Math.min(100, (remainingSeconds / duration) * 100))
            : 0;

    const mood: AvatarMood = isPaused ? "sleep" : isUrgent ? "panic" : "idle";

    async function fireReaction(emoji: string) {
        if (cooldown || !isChatAllowed) return;
        soundEngine.playClick();
        setReactOpen(false);
        setCooldown(true);
        try {
            await matchApi.sendTaunt(matchId, playerId, emoji);
        } catch {
            // ignore rate limit or phase lock
        } finally {
            window.setTimeout(() => setCooldown(false), 2500);
        }
    }

    return (
        <div className= "hud-wrap" >
        <div className={ `hud-bar ${isPaused ? "paused" : isUrgent ? "urgent" : ""}` }>
            <div className="hud-row" >
                <div style={ { display: "flex", alignItems: "center", gap: 8, minWidth: 0 } }>
                    {
                        characterKey?(
              <button
                type = "button"
                onClick = { onOpenRoleModal }
                title = "کارت شخصیت و مأموریت من"
                aria-label="نمایش کارت شخصیت و مأموریت من"
    style = {{ background: "none", border: "none", padding: 0, cursor: "pointer" }
}
              >
    <CartoonAvatar characterId={ characterKey } size = { 38} mood = { mood } />
        </button>
            ) : (
    <span className= "initial-avatar" style = {{ width: 34, height: 34, fontSize: 14 }}>
                🎮
</span>
            )}

<div style={ { minWidth: 0 } }>
    <div style={ { fontSize: 13, fontWeight: 900 } }>
    {
        isPaused
        ? "⏸ متوقف"
            : !timer.isEnabled
                ? "⏱ آزاد"
                : timer.deadlineUtc && remainingSeconds !== null
                    ? `⏱ ${remainingSeconds}s`
                    : "منتظر میزبان"
    }
        </div>
{
    connState !== "connected" && (
        <div style={ { display: "flex", alignItems: "center", gap: 6, fontSize: 10, color: "#fde68a" } }>
            <span>{ connState === "reconnecting" ? "اتصال مجدد..." : "آفلاین"
} </span>
{
    connState === "disconnected" && onManualReconnect && (
        <button
                      type="button"
    className = "taunt-chip"
    style = {{ padding: "1px 6px", fontSize: 10 }
}
onClick = { onManualReconnect }
aria-label="وصل شو (اتصال مجدد به سرور)"
    >
                      🔄 وصل شو
    </button>
                  )}
</div>
              )}
</div>
    </div>

    < div style = {{ display: "flex", alignItems: "center", gap: 5, flexShrink: 0 }}>
        <button
              type="button"
className = {`icon-btn ${!isChatAllowed ? "locked-chat" : ""}`}
disabled = {!isChatAllowed}
title = { isChatAllowed? "ری‌اکشن سریع": "کل‌کل در این فاز قفل است" }
aria-label={ isChatAllowed ? "ارسال ری‌اکشن سریع" : "ری‌اکشن سریع در این فاز قفل است" }
onClick = {() => {
    soundEngine.playClick();
    setReactOpen((v) => !v);
}}
            >
              🎭
</button>

    < button
type = "button"
className = {`icon-btn chat-hud-btn ${!isChatAllowed ? "locked-chat" : ""}`}
title = { isChatAllowed? "چت بازی": "چت در این فاز قفل است" }
aria-label={ isChatAllowed ? "باز کردن چت بازی" : "چت بازی در این فاز قفل است" }
onClick = {() => {
    soundEngine.playClick();
    onOpenChat();
}}
            >
{ isChatAllowed? "💬": "🔒" }
{
    isChatAllowed && unreadChatCount > 0 && (
        <span className="unread-dot" > { unreadChatCount > 9 ? "9+" : unreadChatCount
} </span>
              )}
</button>

    < button
type = "button"
className = "icon-btn"
title = { muted? "روشن کردن صدا": "قطع صدا" }
aria-label={ muted ? "روشن کردن صدای بازی" : "قطع صدای بازی" }
onClick = {() => {
    const next = !muted;
    soundEngine.setMuted(next);
    setMuted(next);
    if (!next) soundEngine.playClick();
}}
            >
{ muted? "🔇": "🔊" }
    </button>

{
    isHost && !isPaused && (
        <button
                type="button"
    className = "icon-btn"
    title = { timer.isEnabled ? "توقف تایمر" : "فعال‌سازی تایمر" }
    aria-label={ timer.isEnabled ? "توقف تایمر خودکار" : "فعال‌سازی تایمر خودکار" }
    onClick = {() => {
        soundEngine.playClick();
        onToggleTimers(!timer.isEnabled);
    }
}
              >
{ timer.isEnabled ? "⏸" : "▶" }
    </button>
            )}
</div>
    </div>

{
    !isPaused && timer.isEnabled && timer.deadlineUtc && remainingSeconds !== null && (
        <div className="hud-progress" >
            <div
              className={ `hud-progress-fill ${isUrgent ? "urgent" : ""}` }
    style = {{ width: `${progressPct}%` }
}
            />
    </div>
        )}

{
    reactOpen && isChatAllowed && (
        <div className="taunt-popover" style = {{ justifyContent: "center" }
}>
{
    QUICK_REACTIONS.map((e) => (
        <button
                key= { e }
                type = "button"
                className = "icon-btn"
                style = {{ fontSize: 18 }}
disabled = { cooldown }
aria-label={ `ارسال ری‌اکشن ${e}` }
onClick = {() => fireReaction(e)}
              >
{ e }
    </button>
            ))}
</div>
        )}
</div>
    </div>
  );
}