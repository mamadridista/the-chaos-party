import { useState } from "react";
import { CartoonAvatar } from "./CartoonAvatars";
import { soundEngine } from "./GameSoundEngine";
import { ROLE_ENCYCLOPEDIA } from "./MiniGameCatalog";
import { HeroVideoBanner } from "./VideoCinematicOverlay";

interface Props {
    displayName: string;
    onDisplayNameChange: (val: string) => void;
    joinCode: string;
    onJoinCodeChange: (val: string) => void;
    loading: boolean;
    error: string | null;
    onCreateRoom: () => void;
    onJoinRoom: () => void;
}

export default function HomeScreen({
    displayName,
    onDisplayNameChange,
    joinCode,
    onJoinCodeChange,
    loading,
    error,
    onCreateRoom,
    onJoinRoom,
}: Props) {
    const [entryMode, setEntryMode] = useState<"create" | "join">(() =>
        joinCode.trim().length > 0 ? "join" : "create"
    );
    const [showGuide, setShowGuide] = useState(false);

    const trimmedName = displayName.trim();
    const trimmedCode = joinCode.trim();

    return (
        <div className= "app-shell" >
        <HeroVideoBanner
        src="/assets/videos/lobby-hero.webm"
    badgeText = "۴ تا ۱۰ نفر • ۱۵ بازی"
    title = "THE CHAOS PARTY"
    subtitle = "بلوف، دیپلماسی، آشوب!"
        />

        <div className="card" >
            <div style={ { marginBottom: 10 } }>
                <label
            htmlFor="player-display-name"
    style = {{ display: "block", fontSize: 12, fontWeight: 700, color: "var(--muted)", marginBottom: 5 }
}
          >
    نام نمایشی تو
        </label>
        < input
id = "player-display-name"
className = "input"
style = {{ marginBottom: 0 }}
value = { displayName }
maxLength = { 64}
onChange = {(e) => onDisplayNameChange(e.target.value)}
placeholder = "نام تو (مثلاً ممد)..."
onKeyDown = {(e) => {
    if (e.key === "Enter" && entryMode === "create" && trimmedName && !loading) {
        onCreateRoom();
    }
}}
          />
    </div>

    < div
role = "tablist"
aria-label="مسیر ورود به بازی"
style = {{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 8, marginBottom: 12 }}
        >
    <button
            type="button"
role = "tab"
aria-selected={ entryMode === "create" }
className = {`btn ${entryMode === "create" ? "btn-primary" : "btn-dark"}`}
style = {{ padding: "10px 8px", fontSize: 13 }}
onClick = {() => {
    soundEngine.playClick();
    setEntryMode("create");
}}
          >
            🚀 ساخت اتاق
    </button>
    < button
type = "button"
role = "tab"
aria-selected={ entryMode === "join" }
className = {`btn ${entryMode === "join" ? "btn-primary" : "btn-dark"}`}
style = {{ padding: "10px 8px", fontSize: 13 }}
onClick = {() => {
    soundEngine.playClick();
    setEntryMode("join");
}}
          >
            🔑 ورود با کد
    </button>
    </div>

{
    error && (
        <div className="error-box" style = {{ marginBottom: 10 }
}>
{ error }
    </div>
        )}

{
    entryMode === "create" ? (
        <div style= {{ display: "flex", flexDirection: "column", gap: 8 }
}>
    <div style={ { fontSize: 12, color: "var(--muted)", lineHeight: 1.6 } }>
        یک اتاق جدید بساز و کدش را برای ۳ تا ۹ دوستت بفرست تا بازی شروع شود.
            </div>
            < button
type = "button"
className = "btn btn-success"
onClick = { onCreateRoom }
disabled = { loading || !trimmedName}
            >
{ loading? "در حال ساخت اتاق...": "ساخت اتاق و دریافت کد 🚀" }
    </button>
    </div>
        ) : (
    <form
            style= {{ display: "flex", flexDirection: "column", gap: 8 }}
onSubmit = {(e) => {
    e.preventDefault();
    if (trimmedCode && trimmedName && !loading) onJoinRoom();
}}
          >
    <div style={ { fontSize: 12, color: "var(--muted)", lineHeight: 1.6 } }>
        کد ۶ حرفی اتاقی که دوستت ساخته را وارد کن:
</div>
    < input
className = "input"
style = {{ marginBottom: 0, textAlign: "center", letterSpacing: 3, fontWeight: 800 }}
value = { joinCode }
maxLength = { 6}
onChange = {(e) => onJoinCodeChange(e.target.value.toUpperCase())}
placeholder = "کد اتاق (مثلاً ABC123)"
aria-label="کد اتاق"
    />
    <button
              type="submit"
className = "btn btn-secondary"
disabled = { loading || !trimmedCode || !trimmedName}
            >
{ loading? "در حال ورود...": "ورود به اتاق دوستت 🔑" }
    </button>
    </form>
        )}
</div>

    < button
type = "button"
className = "btn btn-ghost"
style = {{ fontSize: 13 }}
onClick = {() => {
    soundEngine.playClick();
    setShowGuide((v) => !v);
}}
      >
{ showGuide? "بستن راهنما ✖": "📖 راهنمای بازی و ۱۰ نقش" }
    </button>

{
    showGuide && (
        <div className="card" style = {{ display: "flex", flexDirection: "column", gap: 8 }
}>
    <div style={ { fontSize: 12, color: "#e2e8f0", lineHeight: 1.6 } }>
        <strong>روند بازی: </strong> ساخت یا ورود به اتاق ← آماده شدن همه (۴ تا ۱۰ نفر) ← شروع توسط میزبان.
            </div>
            < div style = {{ fontSize: 11, color: "var(--muted)", marginBottom: 2 }}>
                در حالت تورنمنت، هر بازیکن یک نقش مخفی با قدرت ویژه می‌گیرد:
</div>
{
    ROLE_ENCYCLOPEDIA.map((r) => (
        <div
              key= { r.role }
              className = "player-tile"
              style = {{ flexDirection: "row", alignItems: "center", gap: 10 }}
            >
    <CartoonAvatar characterId={ r.characterKey } size = { 44} mood = "idle" animated = { false} />
        <div style={ { flex: 1 } }>
            <strong style={ { color: "#fde68a", fontSize: 13 } }>
            { r.nameFa } • { r.roleTitleFa }
</strong>
    < div style = {{ fontSize: 12, color: "#e2e8f0" }}> { r.powerFa } </div>
        </div>
        </div>
          ))}
</div>
      )}
</div>
  );
}