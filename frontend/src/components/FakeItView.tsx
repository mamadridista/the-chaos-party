import { useEffect, useState } from "react";
import AnimatedNumber from "./AnimatedNumber";
import { ConfettiBurst } from "./CartoonAvatars";
import { gameFx } from "./gameFx";
import { soundEngine } from "./GameSoundEngine";
import { fakeItApi } from "../services/fakeItApi";
import type { FakeItPublicStateDto } from "../types/miniGames";

interface Props {
    playerId: string;
    isHost: boolean;
    publicState: FakeItPublicStateDto;
    isMultiRound?: boolean;
    isFinalRound?: boolean;
    roundLabel?: string;
    onExitToLobby: () => void;
}

export default function FakeItView({
    playerId,
    isHost,
    publicState,
    isMultiRound,
    isFinalRound,
    roundLabel,
    onExitToLobby,
}: Props) {
    const [fakeText, setFakeText] = useState("");
    const [selectedOptionId, setSelectedOptionId] = useState<string | null>(null);
    const [error, setError] = useState<string | null>(null);
    const [busy, setBusy] = useState(false);

    useEffect(() => {
        setFakeText("");
        setSelectedOptionId(null);
        setError(null);
        if (publicState.phase === 4) {
            gameFx.burstCenter("epic", 22);
        } else if (publicState.phase === 5) {
            gameFx.burstCenter("victory", 32);
        }
    }, [publicState.currentQuestionIndex, publicState.phase]);

    const playerName = (id: string) =>
        publicState.players.find((p) => p.playerId === id)?.displayName ?? "نامشخص";

    async function runAction(fn: () => Promise<unknown>) {
        soundEngine.playCoin();
        setError(null);
        setBusy(true);
        try {
            await fn();
        } catch (err) {
            setError(err instanceof Error ? err.message : "خطا");
        } finally {
            setBusy(false);
        }
    }

    const hasSubmitted = publicState.submittedPlayerIds.includes(playerId);
    const hasVoted = publicState.votedPlayerIds.includes(playerId);
    const totalVotes = Math.max(
        1,
        publicState.options.reduce((acc, o) => acc + (o.voteCount ?? 0), 0)
    );
    const sortedPlayers = [...publicState.players].sort((a, b) => {
        const cpDiff = (publicState.finalCp[b.playerId] ?? 0) - (publicState.finalCp[a.playerId] ?? 0);
        if (cpDiff !== 0) return cpDiff;
        return (publicState.totalFp[b.playerId] ?? 0) - (publicState.totalFp[a.playerId] ?? 0);
    });

    return (
        <div className= "app-shell screen-enter" >
        <ConfettiBurst active={ publicState.phase === 5 } />

            < div className = "mini-title-strip" >
                <strong className="cartoon-heading" style = {{ fontSize: 16 }
}>🎭 Fake It </strong>
    < div style = {{ display: "flex", gap: 5 }}>
    { roundLabel && <span className="badge badge-wait" > { roundLabel } </span>}
<span className="badge badge-epic" >
    { publicState.currentQuestionIndex + 1 } / { publicState.totalQuestions }
    </span>
    </div>
    </div>

    < div className = "stage-board stage-gameshow" >
        <div className="marquee-bulbs" aria-hidden="true" >
            {
                Array.from({ length: 12 }, (_, i) => (
                    <span key= { i } className = {`m-bulb ${i % 2 === 0 ? "b-a" : "b-b"}`} />
          ))}
</div>
    < div className = "spotlight-beam beam-left" />
        <div className="spotlight-beam beam-right" />
            <span className="badge badge-cyan" style = {{ marginBottom: 6, position: "relative", zIndex: 1 }}>
            { publicState.category }
                </span>
                < div style = {{ fontSize: 16, fontWeight: 900, color: "#fef08a", lineHeight: 1.6, textAlign: "center", position: "relative", zIndex: 1 }}>
                { publicState.questionText }
                    </div>
                    </div>

{ publicState.notice && <div className="twist-banner" >⚠️ { publicState.notice } </div> }
{ error && <div className="error-box" > { error } </div> }

{
    publicState.phase === 1 && (
        isHost ? (
            <button
            className= "btn btn-primary btn-sheen"
            disabled = { busy }
    onClick = {() => runAction(() => fakeItApi.startSubmission(publicState.matchId, `${publicState.currentQuestionIndex}:${publicState.phase}`))
}
          >
    شروع بلوف‌سازی 🚀
</button>
        ) : (
    <div className= "card" style = {{ textAlign: "center", fontSize: 12, color: "var(--muted)" }}>
            ⏳ سؤال را بخوان! به‌زودی(یا با شروع میزبان) مرحله بلوف‌سازی آغاز می‌شود...
</div>
        )
      )}

{
    publicState.phase === 2 && (
        <div className="card card-focus" >
            <div style={ { display: "flex", justifyContent: "space-between", marginBottom: 8, fontSize: 12 } }>
                <strong>دروغ باورپذیر بساز </strong>
                    < span className = "badge badge-cyan" >
                        { publicState.submittedPlayerIds.length } / { publicState.players.length }
                        </span>
                        </div>

    {
        hasSubmitted ? (
            <div style= {{ textAlign: "center", marginBottom: isHost ? 10 : 0 }
    }>
        <span className="badge badge-ready" >✓ بلوف تو ثبت شد </span>
    {
        !isHost && (
            <div style={ { fontSize: 11, color: "var(--muted)", marginTop: 6 } }>
            { publicState.submittedPlayerIds.length } از { publicState.players.length } نفر پاسخ داده‌اند؛ منتظر بقیه یا پایان زمان...
        </div>
              )
    }
    </div>
          ) : (
        <form
              style= {{ display: "flex", gap: 6, marginBottom: isHost ? 10 : 0 }
}
onSubmit = {(e) => {
    e.preventDefault();
    if (fakeText.trim().length < 2 || busy) return;
    runAction(() => fakeItApi.submitFakeAnswer(publicState.matchId, playerId, fakeText));
}}
            >
    <input
                className="input"
style = {{ marginBottom: 0, flex: 1 }}
value = { fakeText }
onChange = {(e) => setFakeText(e.target.value)}
placeholder = "جواب جعلی..."
    />
    <button
                type="submit"
className = "btn btn-primary"
style = {{ width: "auto", padding: "0 16px" }}
disabled = { busy || fakeText.trim().length < 2}
              >
    ثبت
    </button>
    </form>
          )}

{
    isHost && (
        <button
              className="btn btn-success"
    disabled = { busy || publicState.submittedPlayerIds.length < 2
}
onClick = {() => runAction(() => fakeItApi.startVoting(publicState.matchId, `${publicState.currentQuestionIndex}:${publicState.phase}`))}
            >
    شروع رأی‌گیری 🗳️
</button>
          )}
</div>
      )}

{
    publicState.phase === 3 && (
        <div className="card card-focus" >
            <div style={ { display: "flex", justifyContent: "space-between", marginBottom: 8, fontSize: 12 } }>
                <strong>جواب واقعی کدومه؟</strong>
                    < span className = "badge badge-wait" >
                        { publicState.votedPlayerIds.length } / { publicState.players.length }
                        </span>
                        </div>

                        < div style = {{ display: "flex", flexDirection: "column", gap: 8, marginBottom: isHost ? 10 : 0 }
}>
{
    publicState.options.map((opt) => {
        const active = selectedOptionId === opt.optionId;
        return (
            <button
                  key= { opt.optionId }
        className = {`btn ${active ? "btn-primary selected-ring" : "btn-dark"}`
    }
                  disabled = { busy }
                  onClick = {() =>
        runAction(async () => {
            await fakeItApi.castVote(publicState.matchId, playerId, opt.optionId);
            setSelectedOptionId(opt.optionId);
        })
                  }
    >
{ opt.displayText } { active ? "✓" : "" }
</button>
              );
            })}
</div>

{
    !isHost && hasVoted && (
        <div style={ { fontSize: 11, color: "var(--muted)", textAlign: "center", marginTop: 8 } }>
              ✓ رأی تو ثبت شد({ publicState.votedPlayerIds.length } از { publicState.players.length } نفر رأی داده‌اند)...
    </div>
          )
}

{
    isHost && (
        <button
              className="btn btn-success"
    disabled = { busy || publicState.votedPlayerIds.length === 0
}
onClick = {() => runAction(() => fakeItApi.resolveQuestion(publicState.matchId, `${publicState.currentQuestionIndex}:${publicState.phase}`))}
            >
    افشای جواب واقعی ✨
</button>
          )}
</div>
      )}

{
    publicState.phase === 4 && (
        <div className="card" >
            <div style={ { fontWeight: 900, color: "#86efac", marginBottom: 10, textAlign: "center", fontSize: 15 } }>
            ✅ { publicState.revealedCorrectAnswer }
    </div>

        < div style = {{ display: "flex", flexDirection: "column", gap: 7, marginBottom: 10 }
}>
{
    publicState.options.map((opt, idx) => {
        const vc = opt.voteCount ?? 0;
        const pct = Math.round((vc / totalVotes) * 100);
        return (
            <div
                  key= { opt.optionId }
        className = {`player-tile lb-row-stagger ${opt.isReal ? "real-answer-tile" : ""}`
    }
                  style = {{ animationDelay: `${idx * 65}ms` }}
    >
    <div style={ { display: "flex", justifyContent: "space-between", alignItems: "center" } }>
        <strong style={ { fontSize: 13 } }> { opt.displayText } </strong>
            < span className = "badge badge-wait" > { vc } رأی </span>
                </div>
                < div className = "hud-progress" style = {{ height: 7, marginTop: 4 }}>
                    <div
                      className={ `hud-progress-fill ${opt.isReal ? "green-striped" : "gold-striped"}` }
style = {{ width: `${pct}%` }}
                    />
    </div>
    < span style = {{ fontSize: 11, color: opt.isReal ? "#86efac" : "var(--muted)" }}>
    { opt.isReal ? "✅ پاسخ واقعی" : `🎭 ${opt.authorIds.map(playerName).join("، ")}` }
        </span>
        </div>
              );
            })}
</div>

{
    isHost ? (
        <button
              className= "btn btn-primary"
              disabled = { busy }
    onClick = {() => runAction(() => fakeItApi.next(publicState.matchId, `${publicState.currentQuestionIndex}:${publicState.phase}`))
}
            >
{ publicState.currentQuestionIndex < publicState.totalQuestions - 1 ? "سؤال بعدی ⏭" : "نتیجه نهایی 🏆" }
    </button>
          ) : (
    <div style= {{ fontSize: 11, color: "var(--muted)", textAlign: "center" }}>
              ⏳ منتظر رفتن به { publicState.currentQuestionIndex < publicState.totalQuestions - 1 ? "سؤال بعدی" : "نتیجه نهایی" }...
</div>
          )}
</div>
      )}

{
    publicState.phase === 5 && (
        <div className="card hero-card" style = {{ textAlign: "center" }
}>
    <h3 className="cartoon-heading" style = {{ marginTop: 0, fontSize: 20 }}>🏆 پایان Fake It </h3>
        < div className = "score-strip" style = {{ justifyContent: "center", marginBottom: 12 }}>
        {
            sortedPlayers.map((p, idx) => (
                <span key= { p.playerId } className = "score-pill" >
                <span>#{ idx + 1} { p.displayName } </span>
                    < span style = {{ color: "#86efac" }}>
                        +<AnimatedNumber value={ publicState.finalCp[p.playerId] ?? 0 } />
                            </span>
                            </span>
            ))}
</div>
    < button className = "btn btn-secondary btn-sheen" onClick = { onExitToLobby } >
    { isFinalRound? "🎭 مراسم افشای بزرگ": isMultiRound ? "جدول امتیازات 📊" : "صفحه اصلی" }
        </button>
        </div>
      )}
</div>
  );
}