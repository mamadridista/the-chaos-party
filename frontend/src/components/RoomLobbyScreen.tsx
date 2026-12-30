import { useState } from "react";
import { soundEngine } from "./GameSoundEngine";
import { ALL_MINI_GAMES, getMiniGameMeta } from "./MiniGameCatalog";
import type { ActiveMiniGameType, RoomDto } from "../types/room";

const ROUND_COUNT_CHOICES = [4, 5, 6, 7, 8, 9, 10];
const MIN_PLAYERS = 4;

interface Props {
    room: RoomDto;
    playerId: string;
    isHost: boolean;
    connState: "connected" | "reconnecting" | "disconnected";
    loading?: boolean;
    error: string | null;
    isMultiRoundMode: boolean;
    onMultiRoundChange: (v: boolean) => void;
    totalRounds: number;
    onTotalRoundsChange: (n: number) => void;
    autoTimersEnabled: boolean;
    onAutoTimersChange: (v: boolean) => void;
    selectedMiniGame: ActiveMiniGameType;
    onSelectedMiniGameChange: (g: ActiveMiniGameType) => void;
    onToggleReady: () => void;
    onStartMatch: () => void;
    onLeaveRoom: () => void;
    onManualReconnect: () => void;
}

export default function RoomLobbyScreen({
    room,
    playerId,
    isHost,
    connState,
    loading = false,
    error,
    isMultiRoundMode,
    onMultiRoundChange,
    totalRounds,
    onTotalRoundsChange,
    autoTimersEnabled,
    onAutoTimersChange,
    selectedMiniGame,
    onSelectedMiniGameChange,
    onToggleReady,
    onStartMatch,
    onLeaveRoom,
    onManualReconnect,
}: Props) {
    const [copyFeedback, setCopyFeedback] = useState<{ text: string; isError?: boolean } | null>(null);
    const [showAdvanced, setShowAdvanced] = useState(false);

    const me = room.players.find((p) => p.playerId === playerId);
    const readyCount = room.players.filter((p) => p.status === 2).length;
    const playerCount = room.players.length;
    const missingPlayers = Math.max(0, MIN_PLAYERS - playerCount);
    const notReadyCount = Math.max(0, playerCount - readyCount);
    const selectedGameMeta = getMiniGameMeta(selectedMiniGame);
    const canWebShare = typeof navigator !== "undefined" && typeof navigator.share === "function";

    const activePreset: "quick" | "tournament" | "single" = !isMultiRoundMode
        ? "single"
        : totalRounds <= 4
            ? "quick"
            : "tournament";

    const startBlockReason = (() => {
        if (room.status !== 1) return "مسابقه در حال شروع است...";
        if (connState !== "connected") return "اتصال به سرور برقرار نیست؛ برای شروع ابتدا متصل شو.";
        if (missingPlayers > 0) return `حداقل ${MIN_PLAYERS} بازیکن لازم است (منتظر ${missingPlayers} نفر دیگر).`;
        if (notReadyCount > 0) return `${readyCount} از ${playerCount} نفر آماده‌اند — منتظر ${notReadyCount} نفر دیگر.`;
        return null;
    })();

    const canStart = !startBlockReason && !loading;

    function showFeedback(text: string, isError = false) {
        setCopyFeedback({ text, isError });
        window.setTimeout(() => setCopyFeedback(null), 2400);
    }

    async function handleCopyCode(code: string) {
        soundEngine.playClick();
        try {
            await navigator.clipboard.writeText(code);
            showFeedback("✓ کد اتاق کپی شد");
        } catch {
            showFeedback("کپی خودکار ممکن نشد؛ کد را دستی کپی کن.", true);
        }
    }

    async function handleShareInvite(code: string) {
        soundEngine.playClick();
        try {
            await navigator.share({
                title: "The Chaos Party",
                text: `بیا بازی The Chaos Party! کد اتاق: ${code}`,
                url: window.location.origin,
            });
        } catch (err) {
            if ((err as { name?: string })?.name !== "AbortError") {
                await handleCopyCode(code);
            }
        }
    }

    function applyQuickPreset() {
        soundEngine.playClick();
        onMultiRoundChange(true);
        onTotalRoundsChange(4);
        onAutoTimersChange(true);
    }

    function applyTournamentPreset() {
        soundEngine.playClick();
        onMultiRoundChange(true);
        onTotalRoundsChange(totalRounds >= 5 ? totalRounds : 6);
        onAutoTimersChange(true);
    }

    function applySinglePreset() {
        soundEngine.playClick();
        onMultiRoundChange(false);
    }

    function handlePickRandomGame() {
        soundEngine.playClick();
        const others = ALL_MINI_GAMES.filter((g) => g.id !== selectedMiniGame);
        const pick = others[Math.floor(Math.random() * others.length)] ?? ALL_MINI_GAMES[0];
        onSelectedMiniGameChange(pick.id);
    }

    return (
        <div className= "app-shell screen-enter" >
        <div className="card hero-card" >
            <div style={ { display: "flex", justifyContent: "space-between", alignItems: "center", gap: 8, flexWrap: "wrap" } }>
                <div style={ { display: "flex", alignItems: "center", gap: 8 } }>
                    <div style={ { fontSize: 26, fontWeight: 900, letterSpacing: 3, color: "#fde68a" } }>
                    { room.code }
                        </div>
                        < button
    type = "button"
    className = "icon-btn"
    onClick = {() => handleCopyCode(room.code)
}
aria-label="کپی کد اتاق"
    >
              📋 کپی
    </button>
{
    canWebShare && (
        <button
                type="button"
    className = "icon-btn"
    onClick = {() => handleShareInvite(room.code)
}
aria-label="دعوت دوستان"
    >
                📤 دعوت
    </button>
            )}
</div>
    < div style = {{ display: "flex", alignItems: "center", gap: 6 }}>
        <span className={ `badge ${connState === "connected" ? "badge-ready" : "badge-wait"}` }>
        { connState === "connected" ? "آنلاین ●" : connState === "reconnecting" ? "اتصال..." : "آفلاین"}
</span>
{
    connState === "disconnected" && (
        <button
                type="button"
    className = "icon-btn"
    onClick = { onManualReconnect }
    title = "اتصال مجدد"
    aria-label="اتصال مجدد به سرور"
        >
                🔄
    </button>
            )
}
</div>
    </div>
{
    copyFeedback && (
        <div
            style={
        {
            marginTop: 6,
                fontSize: 12,
                    color: copyFeedback.isError ? "#fca5a5" : "#86efac",
            }
    }
          >
    { copyFeedback.text }
        </div>
        )
}
</div>

{ error && <div className="error-box" > { error } </div> }

<div className="card" >
    <div style={ { display: "flex", justifyContent: "space-between", fontSize: 13, fontWeight: 800 } }>
        <span>بازیکنان({ playerCount } / 10) </span>
        < span style = {{ color: notReadyCount === 0 && missingPlayers === 0 ? "#86efac" : "var(--muted)", fontWeight: 700 }}>
            آماده: { readyCount }/{playerCount}
                </span>
                </div>

                < div className = "player-grid" >
                {
                    room.players.map((p) => {
                        const isReady = p.status === 2;
                        return (
                            <div
                key= { p.playerId }
                        className = "player-tile"
                        style = {{
                            flexDirection: "row",
                                alignItems: "center",
                                    justifyContent: "space-between",
                                        borderColor: isReady ? "rgba(34,197,94,0.45)" : undefined,
                }
                    }
              >
                        <strong style={{ fontSize: 13 }} >
                { p.displayName } { p.isHost ? "👑" : "" }
</strong>
    < span className = {`badge ${isReady ? "badge-ready" : "badge-wait"}`}>
    { isReady? "آماده ✓": "در انتظار" }
        </span>
        </div>
            );
          })}
</div>

{
    isHost && (
        <div style={ { marginTop: 12, paddingTop: 10, borderTop: "1px solid var(--border)" } }>
            <div style={ { fontSize: 12, fontWeight: 700, color: "var(--muted)", marginBottom: 6 } }>
                حالت بازی:
    </div>
        < div style = {{ display: "grid", gridTemplateColumns: "repeat(3, 1fr)", gap: 6, marginBottom: 8 }
}>
    <button
                type="button"
className = {`btn ${activePreset === "quick" ? "btn-primary" : "btn-dark"}`}
style = {{ padding: "9px 6px", fontSize: 12 }}
disabled = { room.status !== 1 || loading }
onClick = { applyQuickPreset }
    >
                ⚡ سریع(۴)
    </button>
    < button
type = "button"
className = {`btn ${activePreset === "tournament" ? "btn-primary" : "btn-dark"}`}
style = {{ padding: "9px 6px", fontSize: 12 }}
disabled = { room.status !== 1 || loading }
onClick = { applyTournamentPreset }
    >
                🏆 تورنمنت({ totalRounds >= 5 ? totalRounds : 6})
    </button>
    < button
type = "button"
className = {`btn ${activePreset === "single" ? "btn-primary" : "btn-dark"}`}
style = {{ padding: "9px 6px", fontSize: 12 }}
disabled = { room.status !== 1 || loading }
onClick = { applySinglePreset }
    >
                🎯 تک‌بازی
    </button>
    </div>

{
    !isMultiRoundMode ? (
        <div style= {{ marginBottom: 8 }
}>
    <div style={ { display: "flex", gap: 6, alignItems: "center", marginBottom: 6 } }>
        <select
                    className="input"
style = {{ marginBottom: 0, flex: 1 }}
value = { selectedMiniGame }
disabled = { room.status !== 1 || loading }
aria-label="انتخاب مینی‌گیم"
onChange = {(e) => onSelectedMiniGameChange(Number(e.target.value) as ActiveMiniGameType)}
                  >
{
    ALL_MINI_GAMES.map((g) => (
        <option key= { g.id } value = { g.id } >
        { g.id }. { g.titleFa }
    </option>
    ))
}
    </select>
    < button
type = "button"
className = "btn btn-dark"
style = {{ width: "auto", padding: "10px 12px", fontSize: 12 }}
disabled = { room.status !== 1 || loading }
onClick = { handlePickRandomGame }
title = "انتخاب تصادفی مینی‌گیم"
    >
                    🎲 تصادفی
    </button>
    </div>
    < div
style = {{
    fontSize: 12,
        color: "#e2e8f0",
            padding: "7px 10px",
                borderRadius: 8,
                    background: "rgba(255,255,255,0.04)",
                  }}
                >
{ selectedGameMeta.taglineFa }
    </div>
    </div>
            ) : (
    <div style= {{ fontSize: 12, color: "var(--muted)", marginBottom: 6 }}>
    { totalRounds } راند تصادفی بدون تکرار از میان ۱۵ مینی‌گیم • تایمر خودکار: { " " }
<strong style={ { color: autoTimersEnabled ? "#86efac" : "#fde68a" } }>
{ autoTimersEnabled? "روشن": "دستی" }
    </strong>
    </div>
            )}

<button
              type="button"
className = "btn btn-ghost"
style = {{ fontSize: 12, padding: "5px 8px", marginBottom: showAdvanced ? 8 : 6 }}
onClick = {() => {
    soundEngine.playClick();
    setShowAdvanced((v) => !v);
}}
            >
{ showAdvanced? "بستن تنظیمات پیشرفته ▲": "⚙️ تنظیمات پیشرفته ▼" }
    </button>

{
    showAdvanced && (
        <div
                style={
        {
            padding: "10px",
                borderRadius: 10,
                    background: "rgba(255,255,255,0.03)",
                        border: "1px solid var(--border)",
                            marginBottom: 10,
                }
    }
              >
    { isMultiRoundMode && (
            <div style={ { marginBottom: 10 } }>
                <div style={ { fontSize: 12, color: "var(--muted)", marginBottom: 4 } }>
                    تعداد دقیق راندها: <strong style={ { color: "#fde68a" } }> { totalRounds } </strong>
                        </div>
                        < div className = "round-count-row" >
                        {
                            ROUND_COUNT_CHOICES.map((cnt) => (
                                <button
                          key= { cnt }
                          type = "button"
                          className = {`round-pill ${totalRounds === cnt ? "active" : ""}`}
    disabled = { room.status !== 1 || loading }
    onClick = {() => {
        soundEngine.playClick();
        onTotalRoundsChange(cnt);
    }
}
                        >
{ cnt }
    </button>
                      ))}
</div>
    </div>
                )}

<label
                  style={
    {
        display: "flex",
            alignItems: "center",
                gap: 8,
                    fontSize: 12,
                        color: "#e2e8f0",
                            cursor: "pointer",
                  }
}
                >
    <input
                    type="checkbox"
checked = { autoTimersEnabled }
disabled = { room.status !== 1 || loading }
onChange = {(e) => onAutoTimersChange(e.target.checked)}
                  />
                  تایمر خودکار مراحل(پیشنهادی برای ریتم روان بازی)
    </label>
    </div>
            )}
</div>
        )}

<div style={ { display: "flex", flexDirection: "column", gap: 8, marginTop: 8 } }>
    <button
            className="btn btn-secondary"
onClick = { onToggleReady }
disabled = { room.status !== 1 || loading }
    >
{ loading? "در حال ثبت...": me?.status === 2 ? "لغو آمادگی" : "آماده‌ام ✓" }
    </button>

{
    isHost ? (
        <>
        <button
                className= "btn btn-success"
                onClick = { onStartMatch }
    disabled = {!canStart
}
              >
{ loading? "در حال شروع مسابقه...": "شروع مسابقه 🚀" }
    </button>
{
    startBlockReason && (
        <div style={ { fontSize: 12, color: "#fde68a", textAlign: "center" } }>
        { startBlockReason }
            </div>
              )
}
</>
          ) : (
    <div style= {{ fontSize: 12, color: "var(--muted)", textAlign: "center", padding: "4px 0" }}>
    { missingPlayers > 0
        ? `منتظر ورود ${missingPlayers} بازیکن دیگر (${playerCount} از ${MIN_PLAYERS})...`
        : notReadyCount > 0
            ? `${readyCount} از ${playerCount} نفر آماده‌اند — منتظر ${notReadyCount} نفر دیگر...`
            : "همه آماده‌اند! منتظر شروع توسط میزبان..."}
</div>
          )}

{
    room.status === 1 && (
        <button
              className="btn btn-ghost"
    style = {{ fontSize: 12 }
}
onClick = { onLeaveRoom }
disabled = { loading }
    >
{ isHost? "🚪 خروج از اتاق (انتقال میزبانی)": "🚪 خروج از اتاق" }
    </button>
          )}
</div>
    </div>
    </div>
  );
}