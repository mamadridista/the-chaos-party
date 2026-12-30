import { useCallback, useEffect, useRef, useState } from "react";
import { soundEngine } from "./GameSoundEngine";
import { matchApi } from "../services/matchApi";
import type { ChatMessageDto } from "../types/arcade";

interface ChatProps {
    matchId: string;
    playerId: string;
    messages: ChatMessageDto[];
    channel?: "room" | "table";
    isAllowed?: boolean;
    title?: string;
    placeholder?: string;
    quickChips?: string[];
    compact?: boolean;
}

const DEFAULT_ROOM_CHIPS = [
    "مشکوکه! 👀",
    "بی‌گناهم 😇",
    "بهش رأی بدیم 👉",
    "بلوف می‌زنه! 😏",
];

const DEFAULT_TABLE_CHIPS = [
    "تقسیم کنیم؟ 🤝",
    "قول می‌دم ندزدم 🤞",
    "دروغ میگی! 😈",
    "اعتماد دارم 💚",
];

export function InlineMatchChat({
    matchId,
    playerId,
    messages,
    channel = "room",
    isAllowed = true,
    title,
    placeholder,
    quickChips,
    compact = true,
}: ChatProps) {
    const [text, setText] = useState("");
    const [sending, setSending] = useState(false);
    const [chatErr, setChatErr] = useState<string | null>(null);
    const [hasNewBelow, setHasNewBelow] = useState(false);

    const listRef = useRef<HTMLDivElement | null>(null);
    const isNearBottomRef = useRef(true);
    const prevCountRef = useRef(0);

    const filtered = messages.filter((m) =>
        channel === "table" ? m.channel === "table" : m.channel !== "table"
    );

    const scrollToBottom = useCallback(() => {
        const el = listRef.current;
        if (!el) return;
        el.scrollTop = el.scrollHeight;
        isNearBottomRef.current = true;
        setHasNewBelow(false);
    }, []);

    const handleScroll = useCallback(() => {
        const el = listRef.current;
        if (!el) return;
        const distanceFromBottom = el.scrollHeight - el.scrollTop - el.clientHeight;
        const near = distanceFromBottom < 36;
        isNearBottomRef.current = near;
        if (near) setHasNewBelow(false);
    }, []);

    useEffect(() => {
        const count = filtered.length;
        if (count > prevCountRef.current) {
            if (isNearBottomRef.current) {
                scrollToBottom();
            } else {
                setHasNewBelow(true);
            }
        }
        prevCountRef.current = count;
    }, [filtered.length, scrollToBottom]);

    const chips = quickChips ?? (channel === "table" ? DEFAULT_TABLE_CHIPS : DEFAULT_ROOM_CHIPS);

    async function send(msgText: string) {
        const clean = msgText.trim();
        if (!clean || sending || !isAllowed) return;
        soundEngine.playClick();
        setChatErr(null);
        setSending(true);
        try {
            await matchApi.sendChat(matchId, playerId, clean, channel);
            setText("");
            scrollToBottom();
        } catch (err) {
            setChatErr(err instanceof Error ? err.message : "ارسال ممکن نیست");
        } finally {
            setSending(false);
        }
    }

    return (
        <div className= {`chat-box ${channel === "table" ? "chat-table" : ""}`
}>
    <div className="chat-header" >
        <span>{ title ?? (channel === "table" ? "💬 میز خصوصی" : "💬 چت بحث")}</span>
            < span className = {`badge ${isAllowed ? "badge-cyan" : "badge-wait"}`} style = {{ fontSize: 10 }}>
                {!isAllowed ? "🔒 قفل" : channel === "table" ? "فقط این میز" : "همه"}
</span>
    </div>

    < div
ref = { listRef }
onScroll = { handleScroll }
className = "chat-messages"
style = {{ maxHeight: compact ? 128 : 270 }}
      >
    {
        filtered.length === 0 ? (
            <div className= "chat-empty" >
            { isAllowed? "گفتگو رو شروع کن...": "در این فاز قوانین اجازه چت نمی‌دهند." }
            </div>
        ) : (
                filtered.slice(-30).map((m) => {
                    const mine = m.senderId === playerId;
                    return (
                        <div key= { m.messageId } className = {`chat-bubble ${mine ? "mine" : "theirs"}`
                }>
                {!mine && <span className="chat-sender" > { m.senderName } </span>}
                    <span>{ m.text } </span>
                    </div>
                );
          })
        )}
</div>

{
    hasNewBelow && (
        <button
          type="button"
    className = "btn btn-dark"
    style = {{ fontSize: 11, padding: "4px 10px", margin: "4px auto", width: "auto" }
}
onClick = { scrollToBottom }
    >
    پیام جدید ↓
</button>
      )}

{
    chatErr && (
        <div style={ { fontSize: 11, color: "#fca5a5", textAlign: "center" } }> { chatErr } </div>
      )
}

{
    isAllowed && (
        <>
        <div className="chat-chips" >
        {
            chips.map((c) => (
                <button
                key= { c }
                type = "button"
                className = "taunt-chip"
                disabled = { sending }
                onClick = {() => send(c)}
            >
        { c }
            </button>
            ))
}
</div>

    < form
className = "chat-form"
onSubmit = {(e) => {
    e.preventDefault();
    send(text);
}}
          >
    <input
              className="input chat-input"
value = { text }
onChange = {(e) => setText(e.target.value)}
placeholder = { placeholder ?? "پیام..."}
maxLength = { 160}
aria-label="متن پیام چت"
    />
    <button
              type="submit"
className = "btn btn-primary chat-send-btn"
disabled = { sending || !text.trim()}
aria-label="ارسال پیام"
    >
              ➤
</button>
    </form>
    </>
      )}
</div>
  );
}

export function ChatDrawerModal({
    open,
    onClose,
    matchId,
    playerId,
    messages,
    isAllowed,
    channel,
    label,
}: {
    open: boolean;
    onClose: () => void;
    matchId: string;
    playerId: string;
    messages: ChatMessageDto[];
    isAllowed: boolean;
    channel: "room" | "table";
    label?: string | null;
}) {
    const closeBtnRef = useRef<HTMLButtonElement | null>(null);

    useEffect(() => {
        if (!open) return;
        const prevActive = document.activeElement as HTMLElement | null;
        closeBtnRef.current?.focus();

        const handleKeyDown = (e: KeyboardEvent) => {
            if (e.key === "Escape") onClose();
        };
        window.addEventListener("keydown", handleKeyDown);
        return () => {
            window.removeEventListener("keydown", handleKeyDown);
            prevActive?.focus?.();
        };
    }, [open, onClose]);

    if (!open) return null;

    return (
        <div
      className= "cinematic-backdrop"
    style = {{ alignItems: "flex-end", padding: 10 }
}
onClick = { onClose }
role = "dialog"
aria-modal="true"
aria-label={ label ?? "چت بازی" }
    >
    <div
        className="cinematic-stage chat-drawer-sheet"
onClick = {(e) => e.stopPropagation()}
      >
    <div style={ { display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: 8 } }>
        <strong style={ { fontSize: 14 } }> { label ?? "💬 چت بازی"}</strong>
            < button
ref = { closeBtnRef }
type = "button"
className = "icon-btn"
onClick = { onClose }
aria-label="بستن چت"
    >
            ✖
</button>
    </div>
    < InlineMatchChat
matchId = { matchId }
playerId = { playerId }
messages = { messages }
channel = { channel }
isAllowed = { isAllowed }
compact = { false}
    />
    </div>
    </div>
  );
}