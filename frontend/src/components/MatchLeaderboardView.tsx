import { useEffect, useState } from "react";
import AnimatedNumber from "./AnimatedNumber";
import { CartoonAvatar, ConfettiBurst } from "./CartoonAvatars";
import { soundEngine } from "./GameSoundEngine";
import { getMiniGameMeta } from "./MiniGameCatalog";
import RoleAndMissionPanel from "./RoleAndMissionPanel";
import SocialPanel from "./SocialPanel";
import { matchApi } from "../services/matchApi";
import type { PermanentRolePrivateDto } from "../types/arcade";
import type { MatchOverviewDto } from "../types/match";
import type {
    SocialPrivateStateDto,
    SocialPublicStateDto,
} from "../types/social";

interface Props {
    playerId: string;
    isHost: boolean;
    overview: MatchOverviewDto;
    socialPublic: SocialPublicStateDto | null;
    socialPrivate: SocialPrivateStateDto | null;
    rolePrivate: PermanentRolePrivateDto | null;
    onRoleUpdated: (role: PermanentRolePrivateDto) => void;
    onExitToHome: () => void;
}

const TACTICAL_LOCK_SECONDS = 15;

const RANK_ICON = (rank: number) => {
    if (rank === 1) return "🥇";
    if (rank === 2) return "🥈";
    if (rank === 3) return "🥉";
    return `#${rank}`;
};

export default function MatchLeaderboardView({
    playerId,
    isHost,
    overview,
    socialPublic,
    socialPrivate,
    rolePrivate,
    onRoleUpdated,
    onExitToHome,
}: Props) {
    const [busy, setBusy] = useState(false);
    const [tacticalSeconds, setTacticalSeconds] = useState(TACTICAL_LOCK_SECONDS);
    const [tab, setTab] = useState<"none" | "social" | "role">(() =>
        socialPublic?.chaosVote && !socialPublic.chaosVote.isResolved ? "social" : "none"
    );
    const [error, setError] = useState<string | null>(null);

    const isCompleted = overview.status === 7;
    const isPaused = overview.status === 8;
    const canAdvance = overview.status === 4;
    const nextRoundNumber = overview.currentRoundNumber + 1;
    const isNextFinal = nextRoundNumber >= overview.totalRounds;

    useEffect(() => {
        if (!canAdvance) {
            setTacticalSeconds(0);
            return;
        }

        setTacticalSeconds(TACTICAL_LOCK_SECONDS);
        const id = window.setInterval(() => {
            setTacticalSeconds((prev) => {
                if (prev <= 1) {
                    window.clearInterval(id);
                    return 0;
                }
                return prev - 1;
            });
        }, 1000);

        return () => window.clearInterval(id);
    }, [canAdvance, overview.currentRoundNumber]);

    async function handleNextRound() {
        if (tacticalSeconds > 0 || busy || isPaused) return;
        soundEngine.playReady();
        setError(null);
        setBusy(true);
        try {
            await matchApi.advanceToNextRound(overview.matchId, overview.currentRoundNumber);
        } catch (err) {
            setError(err instanceof Error ? err.message : "خطا");
        } finally {
            setBusy(false);
        }
    }

    return (
        <div className= "app-shell screen-enter" >
        <ConfettiBurst active={ isCompleted } />

            < div className = "card hero-card" >
                <div style={ { display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 6 } }>
                    <strong className="cartoon-heading" style = {{ fontSize: 17 }
}>🏆 جدول امتیازات </strong>
    < span className = "badge badge-wait" >
        راند { overview.currentRoundNumber }/{overview.totalRounds}
            </span>
            </div>

            < div style = {{ fontSize: 12, color: "var(--muted)", marginBottom: 10 }}>
            { getMiniGameMeta(overview.currentMiniGame).shortFa } تمام شد
{ overview.crownHolderPlayerId && !overview.hideScoresTemporarily && " • 👑 شکار تاج (+20)" }
</div>

{
    canAdvance && (rolePrivate || socialPublic?.isEnabled) && (
        <div
            style={
        {
            marginBottom: 10,
                padding: "8px 10px",
                    borderRadius: 10,
                        background: "rgba(56, 189, 248, 0.12)",
                            border: "1px solid rgba(56, 189, 248, 0.35)",
                                fontSize: 12,
                                    color: "#e0f2fe",
                                        textAlign: "center",
                                            fontWeight: 700,
            }
    }
          >
            ⚡ فاز تاکتیکی: الان وقت استفاده از نقش، کارت یا خیانت است
    { tacticalSeconds > 0 ? ` (${tacticalSeconds} ثانیه)` : " — آماده شروع راند بعد!" }
    </div>
        )
}

{
    canAdvance && (
        isHost ? (
            <button
              className= "btn btn-success btn-sheen"
              disabled = { busy || isPaused || tacticalSeconds > 0
}
onClick = { handleNextRound }
    >
{ tacticalSeconds > 0
    ? `⏳ فرصت تاکتیکی بازیکنان (${tacticalSeconds}s)`
    : isNextFinal
        ? "شروع فینال طلایی 🔥"
        : `گردونه راند ${nextRoundNumber} 🎡`}
</button>
          ) : (
    <div style= {{ textAlign: "center", fontSize: 12, color: "#fef08a", fontWeight: 800 }}>
    { tacticalSeconds > 0
        ? `⏳ فرصت استفاده از نقش و کارت (${tacticalSeconds}s)`
        : "منتظر میزبان برای شروع راند بعدی..."}
</div>
          )
        )}

{
    isCompleted && (
        <button className="btn btn-primary" onClick = { onExitToHome } >
            🔄 برگشت به لابی(بازی دوباره)
        </button>
        )
}
</div>

{ error && <div className="error-box" > { error } </div> }

<div className="card" >
{
    overview.hideScoresTemporarily ? (
        <div style= {{ textAlign: "center", padding: 14 }}>
            <div style={ { fontSize: 30, marginBottom: 4 } }>🙈</div>
                < strong style = {{ color: "#fef08a", fontSize: 14 }}> جدول امتیازات این راند مخفی است! </strong>
                    </div>
        ) : (
    <div style= {{ display: "flex", flexDirection: "column", gap: 8 }}>
    {
        overview.leaderboard.map((p, idx) => (
            <div
                key= { p.playerId }
                className = {`player-tile lb-row-stagger ${p.hasCrown ? "lb-leader-row" : ""}`}
style = {{
    animationDelay: `${idx * 55}ms`,
        flexDirection: "row",
            justifyContent: "space-between",
                alignItems: "center",
                }}
              >
    <div style={ { display: "flex", alignItems: "center", gap: 10 } }>
        {
            p.playerId === playerId && rolePrivate ? (
                <CartoonAvatar
                      characterId= { rolePrivate.characterKey }
                      size={ 44}
                      mood={ p.rank === 1 ? "victory" : "happy" }
            />
                  ) : (
                <span className={`initial-avatar ${p.hasCrown ? "crown-avatar" : ""}`} style = {{ width: 38, height: 38, fontSize: 15 }}>
                { p.hasCrown ? "👑" : p.displayName.slice(0, 1) }
            </span>
            )}
<strong style={ { fontSize: 13 } }>
{ RANK_ICON(p.rank) } { p.displayName } { p.isHotTarget ? "🔥" : "" }
</strong>
    </div>

    < div style = {{ display: "flex", gap: 6, alignItems: "center" }}>
        {!isCompleted && p.lastRoundCp > 0 && (
            <span className="badge badge-ready" >
                +<AnimatedNumber value={ p.lastRoundCp } />
                    </span>
                  )}
<span className="badge badge-epic" >
    <AnimatedNumber value={ p.totalCp } suffix = " CP" />
        </span>
        </div>
        </div>
            ))}
</div>
        )}
</div>

{
    overview.eventFeed.length > 0 && (
        <div className="highlight-strip" >
        {
            overview.eventFeed.slice(0, 2).map((line, i) => (
                <div key= { i } className = "highlight-pill" > { line } </div>
            ))
        }
            </div>
      )
}

<div className="dual-action-grid" >
{ socialPublic?.isEnabled && (
        <button
            className={ `btn ${tab === "social" ? "btn-primary" : "btn-dark"}` }
style = {{ fontSize: 12, padding: "10px 8px" }}
onClick = {() => {
    soundEngine.playClick();
    setTab((t) => (t === "social" ? "none" : "social"));
}}
          >
{ tab === "social" ? "بستن ✖" : "🌪️ رأی آشوب / اتحاد"}
</button>
        )}
{
    rolePrivate && (
        <button
            className={ `btn ${tab === "role" ? "btn-primary" : "btn-dark"}` }
    style = {{ fontSize: 12, padding: "10px 8px" }
}
onClick = {() => {
    soundEngine.playClick();
    setTab((t) => (t === "role" ? "none" : "role"));
}}
          >
{ tab === "role" ? "بستن ✖" : `🎭 نقش من (${rolePrivate.usesRemaining})`}
</button>
        )}
</div>

{
    tab === "social" && socialPublic?.isEnabled && (
        <SocialPanel
          playerId={ playerId }
    isHost = { isHost }
    isMatchCompleted = { isCompleted }
    players = { overview.leaderboard }
    publicState = { socialPublic }
    privateState = { socialPrivate }
        />
      )
}

{
    tab === "role" && rolePrivate && (
        <RoleAndMissionPanel
          playerId={ playerId }
    players = { overview.leaderboard }
    roleState = { rolePrivate }
    onRoleUpdated = { onRoleUpdated }
        />
      )
}
</div>
  );
}