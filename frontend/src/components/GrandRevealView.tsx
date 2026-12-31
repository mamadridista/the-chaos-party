import { useEffect, useState } from "react";
import AnimatedNumber from "./AnimatedNumber";
import { CartoonAvatar, ConfettiBurst } from "./CartoonAvatars";
import { gameFx } from "./gameFx";
import { soundEngine } from "./GameSoundEngine";
import { ROLE_ENCYCLOPEDIA } from "./MiniGameCatalog";
import { HeroVideoBanner } from "./VideoCinematicOverlay";
import { matchApi } from "../services/matchApi";
import type {
    GrandRevealStateDto,
    PermanentCharacterRole,
    PermanentRolePrivateDto,
} from "../types/arcade";
import type { MatchOverviewDto } from "../types/match";

interface Props {
    playerId: string;
    isHost: boolean;
    overview: MatchOverviewDto;
    grandReveal: GrandRevealStateDto;
    rolePrivate: PermanentRolePrivateDto | null;
    onExitToHome: () => void;
}

export default function GrandRevealView({
    playerId,
    isHost,
    overview,
    grandReveal,
    rolePrivate,
    onExitToHome,
}: Props) {
    const [guesses, setGuesses] = useState<Record<string, PermanentCharacterRole>>(
        () => ({ ...(rolePrivate?.knownRoles ?? {}) })
    );
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState<string | null>(null);

    useEffect(() => {
        if (!rolePrivate?.knownRoles) return;
        setGuesses((prev) => ({ ...rolePrivate.knownRoles, ...prev }));
    }, [rolePrivate?.knownRoles]);

    useEffect(() => {
        if (grandReveal.phase === 2) {
            gameFx.burstCenter("victory", 42);
            gameFx.flash("rgba(250, 204, 21, 0.28)");
        }
    }, [grandReveal.phase]);

    const opponents = overview.leaderboard.filter((p) => p.playerId !== playerId);
    const hasSubmitted = grandReveal.submittedGuessPlayerIds.includes(playerId);
    const allSubmitted = grandReveal.submittedGuessPlayerIds.length >= overview.leaderboard.length;

    async function handleSubmitGuesses() {
        soundEngine.playReady();
        setError(null);
        setBusy(true);
        try {
            await matchApi.submitRoleGuesses(overview.matchId, playerId, guesses);
        } catch (err) {
            setError(err instanceof Error ? err.message : "خطا در ثبت حدس‌ها");
        } finally {
            setBusy(false);
        }
    }

    async function handleFinalize() {
        if (!allSubmitted) return;
        soundEngine.playReady();
        setError(null);
        setBusy(true);
        try {
            await matchApi.finalizeGrandReveal(overview.matchId);
        } catch (err) {
            setError(err instanceof Error ? err.message : "خطا در افشای نهایی");
        } finally {
            setBusy(false);
        }
    }

    if (grandReveal.phase === 1) {
        return (
            <div className= "app-shell screen-enter" >
            <div className="card hero-card" style = {{ textAlign: "center" }
    }>
        <span className="badge badge-wait" >🎭 مراسم افشای بزرگ </span>
            < h3 className = "cartoon-heading" style = {{ margin: "8px 0 4px", fontSize: 19 }
}>
    نقش مخفی بقیه بازیکنان رو حدس بزن
        </h3>
        < p style = {{ margin: 0, fontSize: 12, color: "var(--muted)" }}>
            هر حدس درست +۱۵ CP(کارآگاه گربه +۲۵ CP) • بعد از این مرحله مأموریت‌ها رو می‌شوند!
                </p>
                < div style = {{ marginTop: 8 }}>
                    <span className="badge badge-cyan" >
                        { grandReveal.submittedGuessPlayerIds.length } / { overview.leaderboard.length } ثبت شده
                            </span>
                            </div>
                            </div>

{ error && <div className="error-box" > { error } </div> }

<div className="card" >
{
    hasSubmitted?(
            <div style = {{ textAlign: "center", padding: 14 }} >
    <strong style={ { color: "#86efac", fontSize: 15 } }>✅ حدس‌های تو ثبت شد </strong>
        < p style = {{ color: "var(--muted)", marginBottom: 0, fontSize: 12 }}>
            منتظر بقیه برای افشای نهایی شخصیت‌ها و مأموریت‌ها...
</p>
    </div>
          ) : (
    <div style= {{ display: "flex", flexDirection: "column", gap: 8 }}>
    {
        opponents.map((op) => {
            const knownRole = rolePrivate?.knownRoles[op.playerId];
            return (
                <div key= { op.playerId } className = "player-tile" >
                    <div style={ { display: "flex", justifyContent: "space-between", alignItems: "center" } }>
                        <strong style={ { fontSize: 13 } }> { op.displayName } </strong>
            { knownRole && <span className="badge badge-ready" >🔍 رصد شده </span> }
            </div>
                < select
            className = "input"
            style = {{ marginBottom: 0, marginTop: 4 }
        }
                      value = { guesses[op.playerId] ?? "" }
                      onChange = {(e) => {
            const v = Number(e.target.value) as PermanentCharacterRole;
            if(v) setGuesses((prev) =>({ ...prev, [op.playerId]: v }));
    }}
                    >
    <option value="" > --کدام شخصیت / نقش بود؟ --</option>
{
    ROLE_ENCYCLOPEDIA.map((r) => (
        <option key= { r.role } value = { r.role } >
        { r.nameFa } — { r.roleTitleFa }
    </option>
    ))
}
</select>
    </div>
                );
              })}

<button className="btn btn-primary btn-sheen" disabled = { busy } onClick = { handleSubmitGuesses } >
    ثبت حدس‌های من 🎯
</button>
    </div>
          )}

{
    isHost && allSubmitted && (
        <button
              className="btn btn-success btn-sheen"
    style = {{ marginTop: 10 }
}
disabled = { busy }
onClick = { handleFinalize }
    >
    اجرای افشای نهایی 🔥
</button>
          )}
</div>
    </div>
    );
  }

const top1 = grandReveal.results[0];
const top2 = grandReveal.results[1];
const top3 = grandReveal.results[2];

return (
    <div className= "app-shell screen-enter" >
    <ConfettiBurst active />

    { top1 && (
        <HeroVideoBanner
          src="/assets/videos/victory-celebration.webm"
badgeText = "👑 قهرمان نهایی"
title = {`🏆 ${top1.displayName}`}
subtitle = {`${top1.characterNameFa} • ${top1.finalTotalCp} CP`}
        />
      )}

{
    top1 && (
        <div className="card hero-card podium-stage-card" style = {{ textAlign: "center" }
}>
    <div className="stage-rays-bg gold" />
        <div className="podium-row" style = {{ marginTop: 0, position: "relative", zIndex: 1 }}>
        {
            top2?(
              <div className = "podium-slot podium-2 podium-rise-2" >
                    <CartoonAvatar characterId={ top2.characterKey
        } size = { 56} mood = "happy" />
            <strong style={ { fontSize: 12 } }>🥈 { top2.displayName } </strong>
                < span className = "badge badge-wait" >
                    <AnimatedNumber value={ top2.finalTotalCp } suffix = " CP" />
                        </span>
                        </div>
            ) : <div />}

<div className="podium-slot podium-1 podium-rise-1" >
    <CartoonAvatar characterId={ top1.characterKey } size = { 78} mood = "victory" />
        <strong style={ { fontSize: 15 } }>👑 { top1.displayName } </strong>
            < span className = "badge badge-ready" >
                <AnimatedNumber value={ top1.finalTotalCp } suffix = " CP" />
                    </span>
                    </div>

{
    top3 ? (
        <div className= "podium-slot podium-3 podium-rise-3" >
        <CartoonAvatar characterId={ top3.characterKey } size = { 52} mood = "idle" />
            <strong style={ { fontSize: 12 } }>🥉 { top3.displayName } </strong>
                < span className = "badge badge-wait" >
                    <AnimatedNumber value={ top3.finalTotalCp } suffix = " CP" />
                        </span>
                        </div>
            ) : <div />
}
</div>
    </div>
      )}

<div className="card" >
    <strong className="cartoon-heading" style = {{ display: "block", marginBottom: 10, fontSize: 15 }}>
          🎭 افشای نقش‌ها و مأموریت‌ها
    </strong>
    < div style = {{ display: "flex", flexDirection: "column", gap: 9 }}>
    {
        grandReveal.results.map((r, idx) => (
            <div
              key= { r.playerId }
              className = "reveal-card lb-row-stagger"
              style = {{ animationDelay: `${idx * 70}ms` }}
        >
        <div style={ { display: "flex", alignItems: "center", gap: 10 } }>
            <CartoonAvatar
                  characterId={ r.characterKey }
size = { 60}
mood = { r.finalRank === 1 ? "victory" : r.missionSucceeded ? "happy" : "idle" }
    />
    <div style={ { flex: 1 } }>
        <div style={ { display: "flex", justifyContent: "space-between", alignItems: "center" } }>
            <strong style={ { fontSize: 14 } }>#{ r.finalRank } { r.displayName } </strong>
                < span className = "badge badge-epic" >
                    <AnimatedNumber value={ r.finalTotalCp } suffix = " CP" />
                        </span>
                        </div>
                        < div style = {{ fontSize: 12, color: "#fef08a", fontWeight: 800 }}>
                            { r.characterNameFa }({ r.roleTitleFa })
                            </div>
                            < div style = {{ display: "flex", gap: 5, flexWrap: "wrap", marginTop: 4 }}>
                                <span className={ `badge ${r.missionSucceeded ? "badge-ready" : "badge-wait"}` }>
                                { r.missionSucceeded ? `✅ مأموریت (+${r.missionBonusCp})` : "❌ مأموریت" }
                                    </span>
{
    r.roleGuessBonusCp > 0 && (
        <span className="badge badge-cyan" >🔍 +{ r.roleGuessBonusCp } </span>
                    )
}
{
    r.extraRoleBonusCp > 0 && (
        <span className="badge badge-ready" >🦝 +{ r.extraRoleBonusCp } </span>
                    )
}
</div>
    </div>
    </div>
    < div style = {{ fontSize: 11, color: "var(--muted)" }}>
        <strong>{ r.missionTitleFa }: </strong> {r.missionNote}
            </div>
            </div>
          ))}
</div>

    < button className = "btn btn-primary btn-sheen" style = {{ marginTop: 12 }} onClick = { onExitToHome } >
          🔄 برگشت به لابی(بازی دوباره)
    </button>
    </div>
    </div>
  );
}