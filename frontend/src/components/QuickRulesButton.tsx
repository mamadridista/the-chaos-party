import { useEffect, useState } from "react";
import { getMiniGameMeta } from "./MiniGameCatalog";
import { soundEngine } from "./GameSoundEngine";
import type { ActiveMiniGameType } from "../types/room";

interface Props {
    miniGame: ActiveMiniGameType;
}

export default function QuickRulesButton({ miniGame }: Props) {
    const [open, setOpen] = useState(false);
    const meta = getMiniGameMeta(miniGame);

    useEffect(() => {
        if (!open) return;
        const onKeyDown = (e: KeyboardEvent) => {
            if (e.key === "Escape") setOpen(false);
        };
        window.addEventListener("keydown", onKeyDown);
        return () => window.removeEventListener("keydown", onKeyDown);
    }, [open]);

    return (
        <>
        <button
        type= "button"
    className = "icon-btn"
    aria-label="راهنمای سریع این بازی"
    title = "قوانین این بازی"
    onClick = {() => {
        soundEngine.playClick();
        setOpen(true);
    }
}
      >
        ❓
</button>

{
    open && (
        <div
          role="dialog"
    aria-modal="true"
    aria-label={ `قوانین ${meta.titleFa}` }
    onClick = {() => setOpen(false)
}
style = {{
    position: "fixed",
        inset: 0,
            zIndex: 120,
                background: "rgba(2, 6, 23, 0.82)",
                    display: "flex",
                        alignItems: "center",
                            justifyContent: "center",
                                padding: 16,
          }}
        >
    <div
            className="card"
onClick = {(e) => e.stopPropagation()}
style = {{ width: "100%", maxWidth: 420, margin: 0 }}
          >
    <div
              style={
    {
        display: "flex",
            justifyContent: "space-between",
                alignItems: "center",
                    marginBottom: 8,
              }
}
            >
    <strong style={ { fontSize: 15, color: "#fde68a" } }>
                📖 قوانین: { meta.titleFa }
</strong>
    < button
type = "button"
className = "icon-btn"
aria-label="بستن راهنما"
onClick = {() => setOpen(false)}
              >
                ✖
</button>
    </div>
    < p style = {{ fontSize: 13, color: "#f8fafc", lineHeight: 1.7, margin: "0 0 12px" }}>
    { meta.taglineFa }
        </p>
        < button
type = "button"
className = "btn btn-primary"
style = {{ width: "100%" }}
onClick = {() => setOpen(false)}
            >
    متوجه شدم ✓
</button>
    </div>
    </div>
      )}
</>
  );
}