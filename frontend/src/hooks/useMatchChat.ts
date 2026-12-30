import { useCallback, useEffect, useRef, useState } from "react";
import { soundEngine } from "../components/GameSoundEngine";
import type { ChatMessageDto } from "../types/arcade";

export function useMatchChat(playerId: string) {
    const [chatMessages, setChatMessages] = useState<ChatMessageDto[]>([]);
    const [chatOpen, setChatOpen] = useState(false);
    const [unreadChat, setUnreadChat] = useState(0);
    const chatOpenRef = useRef<boolean>(false);

    useEffect(() => {
        chatOpenRef.current = chatOpen;
        if (chatOpen) setUnreadChat(0);
    }, [chatOpen]);

    const receiveChatMessage = useCallback(
        (msg: ChatMessageDto) => {
            if (msg.senderId !== playerId) {
                soundEngine.playChat();
                if (msg.channel !== "table" && !chatOpenRef.current) {
                    setUnreadChat((c) => c + 1);
                }
            }
            setChatMessages((prev) => {
                if (prev.some((m) => m.messageId === msg.messageId)) return prev;
                return [...prev, msg].slice(-60);
            });
        },
        [playerId]
    );

    const clearTableChat = useCallback(() => {
        setChatMessages((prev) => prev.filter((m) => m.channel !== "table"));
    }, []);

    const resetChat = useCallback(() => {
        setChatMessages([]);
        setChatOpen(false);
        setUnreadChat(0);
    }, []);

    return {
        chatMessages,
        setChatMessages,
        chatOpen,
        setChatOpen,
        unreadChat,
        setUnreadChat,
        receiveChatMessage,
        clearTableChat,
        resetChat,
    };
}