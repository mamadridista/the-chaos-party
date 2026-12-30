import { type ReactNode, useCallback, useEffect, useRef, useState } from "react";
import type * as signalR from "@microsoft/signalr";
import AnimatedArenaBackdrop, { type ArenaTheme } from "./components/AnimatedArenaBackdrop";
import ChaosRouletteModal from "./components/ChaosRouletteModal";
import FakeItView from "./components/FakeItView";
import FindTheSpyView from "./components/FindTheSpyView";
import GameFxLayer from "./components/GameFxLayer";
import { soundEngine } from "./components/GameSoundEngine";
import GrandRevealView from "./components/GrandRevealView";
import HomeScreen from "./components/HomeScreen";
import { LiveTauntToasts } from "./components/LiveTauntOverlay";
import { ChatDrawerModal } from "./components/MatchChatBox";
import MatchLeaderboardView from "./components/MatchLeaderboardView";
import PartyArcadeView from "./components/PartyArcadeView";
import PhaseTimerBar from "./components/PhaseTimerBar";
import RoleAndMissionPanel from "./components/RoleAndMissionPanel";
import RoleRevealModal from "./components/RoleRevealModal";
import RoomLobbyScreen from "./components/RoomLobbyScreen";
import SocialPanel from "./components/SocialPanel";
import { VideoCinematicOverlay } from "./components/VideoCinematicOverlay";
import WhoWouldView from "./components/WhoWouldView";
import { useMatchChat } from "./hooks/useMatchChat";
import { useMatchOverlays } from "./hooks/useMatchOverlays";
import { ensureAuthSession, readStoredSession } from "./services/apiClient";
import { arcadeApi } from "./services/arcadeApi";
import { fakeItApi } from "./services/fakeItApi";
import { findTheSpyApi } from "./services/findTheSpyApi";
import { matchApi } from "./services/matchApi";
import { roomApi } from "./services/roomApi";
import { createChaosHubConnection } from "./services/signalRClient";
import { socialApi } from "./services/socialApi";
import { whoWouldApi } from "./services/whoWouldApi";
import QuickRulesButton from "./components/QuickRulesButton";
import { useUserPreferences } from "./hooks/useUserPreferences";
import type {
    ArcadePrivateStateDto,
    ArcadePublicStateDto,
    GrandRevealStateDto,
    PermanentRolePrivateDto,
} from "./types/arcade";
import type {
    FindTheSpyPrivateInfoDto,
    FindTheSpyPublicStateDto,
} from "./types/findTheSpy";
import type {
    MatchOverviewDto,
    MatchReconnectSnapshotDto,
    PhaseTimerDto,
} from "./types/match";
import type {
    FakeItPublicStateDto,
    WhoWouldPublicStateDto,
} from "./types/miniGames";
import type { ActiveMiniGameType, RoomDto } from "./types/room";
import type {
    SocialPrivateStateDto,
    SocialPublicStateDto,
} from "./types/social";

const DISPLAY_NAME_KEY = "chaos_party_display_name_v3";
const LAST_MATCH_ID_KEY = "chaos_party_last_match_id_v3";
const LAST_ROOM_ID_KEY = "chaos_party_last_room_id_v3";

function safeGetStorage(key: string): string | null {
    try {
        return localStorage.getItem(key);
    } catch {
        return null;
    }
}

function safeSetStorage(key: string, value: string): void {
    try {
        localStorage.setItem(key, value);
    } catch {
        // ignore storage quota/WebView restrictions
    }
}

function safeRemoveStorage(key: string): void {
    try {
        localStorage.removeItem(key);
    } catch {
        // ignore storage restrictions
    }
}

function readStateVersion(dto: unknown): number | undefined {
    const v = (dto as { stateVersion?: unknown } | null)?.stateVersion;
    return typeof v === "number" && v > 0 ? v : undefined;
}

export default function App() {
    const [playerId, setPlayerId] = useState<string>(() => readStoredSession()?.playerId ?? "");
    const [displayName, setDisplayName] = useState(
        () => safeGetStorage(DISPLAY_NAME_KEY) ?? readStoredSession()?.displayName ?? "Player"
    );
    const [joinCode, setJoinCode] = useState("");
    const [isMultiRoundMode, setIsMultiRoundMode] = useState(true);
    const [totalRounds, setTotalRounds] = useState(5);
    const [autoTimersEnabled, setAutoTimersEnabled] = useState(true);
    const [selectedMiniGame, setSelectedMiniGame] = useState<ActiveMiniGameType>(4);

    const [room, setRoom] = useState<RoomDto | null>(null);
    const [sessionMeta, setSessionMeta] = useState<{
        roomId: string;
        roomCode: string;
        hostPlayerId: string;
    } | null>(null);
    const [matchOverview, setMatchOverview] = useState<MatchOverviewDto | null>(null);
    const [phaseTimer, setPhaseTimer] = useState<PhaseTimerDto | null>(null);
    const [showLeaderboard, setShowLeaderboard] = useState(false);
    const [enteredGrandReveal, setEnteredGrandReveal] = useState(false);

    const [ftsState, setFtsState] = useState<FindTheSpyPublicStateDto | null>(null);
    const [ftsPrivate, setFtsPrivate] = useState<FindTheSpyPrivateInfoDto | null>(null);
    const [fakeItState, setFakeItState] = useState<FakeItPublicStateDto | null>(null);
    const [whoWouldState, setWhoWouldState] = useState<WhoWouldPublicStateDto | null>(null);
    const [arcadePublic, setArcadePublic] = useState<ArcadePublicStateDto | null>(null);
    const [arcadePrivate, setArcadePrivate] = useState<ArcadePrivateStateDto | null>(null);

    const [socialPublic, setSocialPublic] = useState<SocialPublicStateDto | null>(null);
    const [socialPrivate, setSocialPrivate] = useState<SocialPrivateStateDto | null>(null);
    const [rolePrivate, setRolePrivate] = useState<PermanentRolePrivateDto | null>(null);
    const [grandReveal, setGrandReveal] = useState<GrandRevealStateDto | null>(null);

    const {
        chatMessages,
        setChatMessages,
        chatOpen,
        setChatOpen,
        unreadChat,
        setUnreadChat,
        receiveChatMessage,
        clearTableChat,
        resetChat,
    } = useMatchChat(playerId);

    const {
        drawerTab,
        setDrawerTab,
        roleModalOpen,
        setRoleModalOpen,
        rouletteState,
        setRouletteState,
        cinematic,
        taunts,
        triggerCinematic,
        closeCinematic,
        closeRoulette,
        pushTaunt,
        resetOverlays,
    } = useMatchOverlays();

    const { prefs, toggleReducedMotion, toggleLowEffects } = useUserPreferences();
    const [restoringSession, setRestoringSession] = useState(true);
    const [error, setError] = useState<string | null>(null);
    const [loading, setLoading] = useState(false);
    const [hubRestartSeq, setHubRestartSeq] = useState(0);
    const [connState, setConnState] = useState<"connected" | "reconnecting" | "disconnected">("disconnected");

    const hubRef = useRef<signalR.HubConnection | null>(null);
    const lastRoundRef = useRef<number>(0);
    const lastBetrayalCountRef = useRef<number>(0);
    const victoryShownRef = useRef<boolean>(false);
    const activeMatchIdRef = useRef<string | null>(null);
    const activeRoomCodeRef = useRef<string | null>(null);
    const roomHostRef = useRef<string>("");
    const syncSeqRef = useRef<number>(0);
    const auxSyncSeqRef = useRef<number>(0);
    const channelVersionsRef = useRef<Record<string, number>>({});

    const resetChannelVersions = useCallback((initialVersion = 0) => {
        channelVersionsRef.current = {
            overview: initialVersion,
            timer: initialVersion,
            fts: initialVersion,
            fakeIt: initialVersion,
            whoWould: initialVersion,
            arcadePublic: initialVersion,
            arcadePrivate: initialVersion,
            socialPublic: initialVersion,
            socialPrivate: initialVersion,
            rolePrivate: initialVersion,
            grandReveal: initialVersion,
        };
    }, []);

    const acceptVersion = useCallback((channel: string, dto: unknown): boolean => {
        const incoming = readStateVersion(dto);
        if (incoming === undefined) return true;
        const current = channelVersionsRef.current[channel] ?? 0;
        if (incoming < current) return false;
        channelVersionsRef.current[channel] = incoming;
        return true;
    }, []);

    useEffect(() => {
        safeSetStorage(DISPLAY_NAME_KEY, displayName);
    }, [displayName]);

    useEffect(() => {
        activeMatchIdRef.current = matchOverview?.matchId ?? null;
    }, [matchOverview?.matchId]);

    useEffect(() => {
        activeRoomCodeRef.current = sessionMeta?.roomCode ?? room?.code ?? null;
    }, [sessionMeta?.roomCode, room?.code]);

    useEffect(() => {
        roomHostRef.current = room?.hostPlayerId ?? sessionMeta?.hostPlayerId ?? "";
    }, [room?.hostPlayerId, sessionMeta?.hostPlayerId]);

    const clearMiniGameStates = useCallback(() => {
        setFtsState(null);
        setFtsPrivate(null);
        setFakeItState(null);
        setWhoWouldState(null);
        setArcadePublic(null);
        setArcadePrivate(null);
    }, []);

    const applyReconnectSnapshot = useCallback((snap: MatchReconnectSnapshotDto) => {
        safeSetStorage(LAST_MATCH_ID_KEY, snap.overview.matchId);
        safeRemoveStorage(LAST_ROOM_ID_KEY);

        activeMatchIdRef.current = snap.overview.matchId;
        activeRoomCodeRef.current = snap.overview.roomCode;
        syncSeqRef.current += 1;
        auxSyncSeqRef.current += 1;
        resetChannelVersions(readStateVersion(snap.overview) ?? 0);

        setRoom(null);
        setSessionMeta({
            roomId: snap.overview.roomId,
            roomCode: snap.overview.roomCode,
            hostPlayerId: snap.overview.hostPlayerId,
        });
        setMatchOverview(snap.overview);
        setPhaseTimer(snap.timer);
        lastRoundRef.current = snap.overview.currentRoundNumber;
        lastBetrayalCountRef.current = snap.socialPublic?.betrayals.length ?? 0;

        setFtsState(snap.findTheSpyPublic);
        setFtsPrivate(snap.findTheSpyPrivate);
        setFakeItState(snap.fakeItPublic);
        setWhoWouldState(snap.whoWouldPublic);
        setArcadePublic(snap.arcadePublic);
        setArcadePrivate(snap.arcadePrivate);
        setSocialPublic(snap.socialPublic);
        setSocialPrivate(snap.socialPrivate);
        setRolePrivate(snap.rolePrivate);
        setGrandReveal(snap.grandReveal);
        if (snap.recentChat) setChatMessages(snap.recentChat);

        if (snap.grandReveal && snap.grandReveal.phase !== 0) {
            setEnteredGrandReveal(true);
            setShowLeaderboard(false);
        } else if (snap.overview.isMultiRound && snap.overview.status === 4) {
            setShowLeaderboard(true);
        } else {
            setShowLeaderboard(false);
        }
    }, [resetChannelVersions, setChatMessages]);

    // TECH-01: بازیابی Match فعال از طریق HTTP در صورت از دست رفتن رویداد SignalR MatchStarted
    const recoverActiveMatchIfMissing = useCallback(
        async (pid: string, isCancelled?: () => boolean): Promise<boolean> => {
            if (!pid || activeMatchIdRef.current) return false;
            try {
                const activeMatch = await matchApi.getActiveForPlayer(pid);
                if (isCancelled?.() || !activeMatch || activeMatchIdRef.current) return false;
                const snap = await matchApi.reconnect(activeMatch.overview.matchId, pid);
                if (isCancelled?.() || activeMatchIdRef.current) return false;
                applyReconnectSnapshot(snap);
                return true;
            } catch {
                return false;
            }
        },
        [applyReconnectSnapshot]
    );

    const syncMiniGameState = useCallback(
        (matchId: string, miniGame: ActiveMiniGameType, pid: string) => {
            const seq = ++syncSeqRef.current;
            clearMiniGameStates();

            const isStale = () => seq !== syncSeqRef.current || activeMatchIdRef.current !== matchId;

            if (miniGame === 1) {
                findTheSpyApi.getState(matchId, pid).then(({ publicState, privateInfo }) => {
                    if (isStale() || !acceptVersion("fts", publicState)) return;
                    setFtsState(publicState);
                    setFtsPrivate(privateInfo);
                }).catch((err) => {
                    if (!isStale()) console.warn("Failed to sync FindTheSpy state:", err);
                });
            } else if (miniGame === 2) {
                fakeItApi.getState(matchId).then((s) => {
                    if (isStale() || !acceptVersion("fakeIt", s)) return;
                    setFakeItState(s);
                }).catch((err) => {
                    if (!isStale()) console.warn("Failed to sync FakeIt state:", err);
                });
            } else if (miniGame === 3) {
                whoWouldApi.getState(matchId).then((s) => {
                    if (isStale() || !acceptVersion("whoWould", s)) return;
                    setWhoWouldState(s);
                }).catch((err) => {
                    if (!isStale()) console.warn("Failed to sync WhoWould state:", err);
                });
            } else {
                arcadeApi.getState(matchId, pid).then(({ publicState, privateState }) => {
                    if (isStale()) return;
                    if (acceptVersion("arcadePublic", publicState)) setArcadePublic(publicState);
                    if (acceptVersion("arcadePrivate", privateState)) setArcadePrivate(privateState);
                }).catch((err) => {
                    if (!isStale()) console.warn("Failed to sync Arcade state:", err);
                });
            }
        },
        [clearMiniGameStates, acceptVersion]
    );

    const syncAuxStates = useCallback((matchId: string, pid: string) => {
        const seq = ++auxSyncSeqRef.current;
        const isStale = () => seq !== auxSyncSeqRef.current || activeMatchIdRef.current !== matchId;

        socialApi.getState(matchId, pid).then(({ publicState, privateState }) => {
            if (isStale()) return;
            if (acceptVersion("socialPublic", publicState)) {
                lastBetrayalCountRef.current = publicState.betrayals.length;
                setSocialPublic(publicState);
            }
            if (acceptVersion("socialPrivate", privateState)) {
                setSocialPrivate(privateState);
            }
        }).catch((err) => {
            if (!isStale()) console.warn("Failed to sync social state:", err);
        });
        matchApi.getPermanentRole(matchId, pid).then((r) => {
            if (isStale() || !acceptVersion("rolePrivate", r)) return;
            setRolePrivate(r);
        }).catch((err) => {
            if (!isStale()) console.warn("Failed to sync role state:", err);
        });
    }, [acceptVersion]);

    // Boot: authenticate + restore active Match OR Waiting Lobby
    useEffect(() => {
        let cancelled = false;
        async function bootstrap() {
            const tg = (
                window as unknown as {
                    Telegram?: {
                        WebApp?: {
                            ready: () => void;
                            expand?: () => void;
                            initData?: string;
                            initDataUnsafe?: { user?: { first_name?: string } };
                        };
                    };
                }
            ).Telegram?.WebApp;

            let preferredName: string | undefined;
            let initData: string | undefined;
            if (tg) {
                tg.ready();
                tg.expand?.();
                initData = tg.initData || undefined;
                preferredName = tg.initDataUnsafe?.user?.first_name;
            }

            try {
                const session = await ensureAuthSession(preferredName, initData);
                if (cancelled) return;
                setPlayerId(session.playerId);
                if (preferredName) setDisplayName(preferredName);

                const savedMatchId = safeGetStorage(LAST_MATCH_ID_KEY);
                if (savedMatchId) {
                    try {
                        const snap = await matchApi.reconnect(savedMatchId, session.playerId);
                        if (!cancelled) {
                            applyReconnectSnapshot(snap);
                            return;
                        }
                    } catch {
                        safeRemoveStorage(LAST_MATCH_ID_KEY);
                    }
                }

                const activeMatch = await matchApi.getActiveForPlayer(session.playerId);
                if (activeMatch && !cancelled) {
                    const snap = await matchApi.reconnect(activeMatch.overview.matchId, session.playerId);
                    if (!cancelled) {
                        applyReconnectSnapshot(snap);
                        return;
                    }
                }

                const savedRoomId = safeGetStorage(LAST_ROOM_ID_KEY);
                const waitingRoom = savedRoomId
                    ? (await roomApi.getRoom(savedRoomId).catch(() => null)) ?? (await roomApi.getActiveWaitingRoom().catch(() => null))
                    : await roomApi.getActiveWaitingRoom().catch(() => null);

                if (waitingRoom && waitingRoom.status === 1 && !cancelled) {
                    setRoom(waitingRoom);
                    setSessionMeta({
                        roomId: waitingRoom.id,
                        roomCode: waitingRoom.code,
                        hostPlayerId: waitingRoom.hostPlayerId,
                    });
                } else {
                    safeRemoveStorage(LAST_ROOM_ID_KEY);
                }
            } catch (err) {
                if (!cancelled) {
                    setError(err instanceof Error ? err.message : "خطا در برقراری نشست اولیه");
                }
            } finally {
                if (!cancelled) setRestoringSession(false);
            }
        }

        bootstrap();
        return () => { cancelled = true; };
    }, [applyReconnectSnapshot]);

    // Handle pagehide disconnect and foreground recovery
    useEffect(() => {
        if (!playerId) return;

        const handlePageHide = () => {
            if (activeMatchIdRef.current) {
                matchApi.disconnectBeacon(activeMatchIdRef.current, playerId);
            }
        };

        const recoverForeground = () => {
            const mId = activeMatchIdRef.current;
            if (mId) {
                matchApi.reconnect(mId, playerId).then((snap) => applyReconnectSnapshot(snap)).catch(() => { });
            } else if (activeRoomCodeRef.current) {
                void recoverActiveMatchIfMissing(playerId);
            }
            if (hubRef.current && hubRef.current.state === "Disconnected") {
                setHubRestartSeq((s) => s + 1);
            }
        };

        const handleVisibility = () => {
            if (document.visibilityState === "visible") recoverForeground();
        };
        const handlePageShow = (ev: PageTransitionEvent) => {
            if (ev.persisted) recoverForeground();
        };

        window.addEventListener("pagehide", handlePageHide);
        window.addEventListener("pageshow", handlePageShow);
        document.addEventListener("visibilitychange", handleVisibility);
        return () => {
            window.removeEventListener("pagehide", handlePageHide);
            window.removeEventListener("pageshow", handlePageShow);
            document.removeEventListener("visibilitychange", handleVisibility);
        };
    }, [playerId, applyReconnectSnapshot, recoverActiveMatchIfMissing]);

    const activeChannelCode = sessionMeta?.roomCode ?? room?.code ?? null;
    useEffect(() => {
        if (!activeChannelCode || !playerId) return;

        let disposed = false;

        const connection = createChaosHubConnection({
            onRoomUpdated: (updatedRoom) => {
                if (disposed) return;
                if (!updatedRoom.players.some((p) => p.playerId === playerId)) {
                    setRoom(null);
                    setSessionMeta(null);
                    safeRemoveStorage(LAST_ROOM_ID_KEY);
                    return;
                }
                setRoom(updatedRoom);
                setSessionMeta({
                    roomId: updatedRoom.id,
                    roomCode: updatedRoom.code,
                    hostPlayerId: updatedRoom.hostPlayerId,
                });
            },
            onMatchStarted: ({ roomId, roomCode, matchId, miniGame }) => {
                if (disposed) return;
                safeSetStorage(LAST_MATCH_ID_KEY, matchId);
                safeRemoveStorage(LAST_ROOM_ID_KEY);

                activeMatchIdRef.current = matchId;
                activeRoomCodeRef.current = roomCode;
                resetChannelVersions(0);
                victoryShownRef.current = false;
                lastBetrayalCountRef.current = 0;
                setError(null);
                setRoom(null);
                setShowLeaderboard(false);
                setEnteredGrandReveal(false);
                setGrandReveal(null);
                setRolePrivate(null);
                setDrawerTab("none");
                setChatMessages([]);
                setUnreadChat(0);
                setSessionMeta((prev) => ({
                    roomId,
                    roomCode,
                    hostPlayerId: prev?.hostPlayerId ?? roomHostRef.current,
                }));

                matchApi.getOverview(matchId).then((overview) => {
                    if (disposed || activeMatchIdRef.current !== matchId || !acceptVersion("overview", overview)) return;
                    setMatchOverview(overview);
                    setSessionMeta({ roomId: overview.roomId, roomCode: overview.roomCode, hostPlayerId: overview.hostPlayerId });
                    lastRoundRef.current = overview.currentRoundNumber;
                    if (overview.isMultiRound) {
                        setRoleModalOpen(true);
                        syncAuxStates(matchId, playerId);
                    }
                }).catch((err) => {
                    if (!disposed) console.warn("Failed to load match overview on start:", err);
                });
                syncMiniGameState(matchId, miniGame, playerId);
            },
            onMatchUpdated: (overview) => {
                if (disposed || !acceptVersion("overview", overview)) return;
                activeMatchIdRef.current = overview.matchId;
                setMatchOverview(overview);
                const isActiveStage = overview.status === 2 || overview.status === 5;
                if (isActiveStage && overview.currentRoundNumber !== lastRoundRef.current) {
                    lastRoundRef.current = overview.currentRoundNumber;
                    setError(null);
                    setShowLeaderboard(false);
                    setDrawerTab("none");
                    clearTableChat();
                    setRouletteState({
                        roundNumber: overview.currentRoundNumber,
                        totalRounds: overview.totalRounds,
                        miniGame: overview.currentMiniGame,
                        twist: overview.currentTwist,
                        twistLabel: overview.currentTwistLabel,
                    });
                    syncMiniGameState(overview.matchId, overview.currentMiniGame, playerId);
                    if (overview.isMultiRound) syncAuxStates(overview.matchId, playerId);
                }
            },
            onTimerUpdated: (timer) => {
                if (!disposed && acceptVersion("timer", timer)) setPhaseTimer(timer);
            },
            onFindTheSpyStateUpdated: (state) => {
                if (!disposed && acceptVersion("fts", state)) setFtsState(state);
            },
            onFindTheSpyPrivateInfo: (info) => {
                if (!disposed) setFtsPrivate(info);
            },
            onFakeItStateUpdated: (state) => {
                if (!disposed && acceptVersion("fakeIt", state)) setFakeItState(state);
            },
            onWhoWouldStateUpdated: (state) => {
                if (!disposed && acceptVersion("whoWould", state)) setWhoWouldState(state);
            },
            onArcadePublicStateUpdated: (state) => {
                if (!disposed && acceptVersion("arcadePublic", state)) setArcadePublic(state);
            },
            onArcadePrivateStateUpdated: (state) => {
                if (!disposed && acceptVersion("arcadePrivate", state)) setArcadePrivate(state);
            },
            onSocialPublicStateUpdated: (state) => {
                if (disposed || !acceptVersion("socialPublic", state)) return;
                if (state.betrayals.length > lastBetrayalCountRef.current) {
                    const latest = state.betrayals[0];
                    triggerCinematic(
                        "betrayal",
                        "🗡️ خیانت رسمی!",
                        `${latest.betrayerName} به ${latest.targetName} خیانت کرد (+${latest.rewardCp} CP)`,
                        "masked_raccoon"
                    );
                }
                lastBetrayalCountRef.current = state.betrayals.length;
                setSocialPublic(state);
            },
            onSocialPrivateStateUpdated: (state) => {
                if (!disposed && acceptVersion("socialPrivate", state)) setSocialPrivate(state);
            },
            onRolePrivateStateUpdated: (state) => {
                if (!disposed && acceptVersion("rolePrivate", state)) setRolePrivate(state);
            },
            onGrandRevealUpdated: (reveal) => {
                if (disposed || !acceptVersion("grandReveal", reveal)) return;
                setGrandReveal(reveal);
                if (reveal.phase === 2) {
                    setEnteredGrandReveal(true);
                    if (!victoryShownRef.current) {
                        victoryShownRef.current = true;
                        const champ = reveal.results[0];
                        triggerCinematic(
                            "victory",
                            champ ? `👑 قهرمان: ${champ.displayName}` : "🏆 پایان مسابقه!",
                            champ ? `${champ.characterNameFa} • ${champ.finalTotalCp} CP` : undefined,
                            champ?.characterKey
                        );
                    }
                }
            },
            onLiveTauntReceived: (taunt) => {
                if (!disposed) pushTaunt(taunt);
            },
            onChatMessageReceived: (msg) => {
                if (!disposed) receiveChatMessage(msg);
            },
            onReconnected: () => {
                if (disposed) return;
                const code = activeRoomCodeRef.current;
                const mId = activeMatchIdRef.current;
                const rejoin = code
                    ? connection.invoke("JoinRoomChannel", code, playerId).catch((err) => {
                        console.warn("Failed to rejoin room channel after reconnect:", err);
                    })
                    : Promise.resolve();
                rejoin.finally(() => {
                    if (disposed) return;
                    if (mId) {
                        matchApi
                            .reconnect(mId, playerId)
                            .then((snap) => {
                                if (!disposed) applyReconnectSnapshot(snap);
                            })
                            .catch((err) => {
                                if (!disposed) console.warn("Failed to reconnect match snapshot:", err);
                            });
                    } else {
                        void recoverActiveMatchIfMissing(playerId, () => disposed);
                    }
                });
            },
            onConnectionStateChange: (state) => {
                if (!disposed) setConnState(state);
            },
        });

        hubRef.current = connection;
        setConnState("reconnecting");

        connection
            .start()
            .then(() => {
                if (disposed) return;
                return connection.invoke("JoinRoomChannel", activeChannelCode, playerId).then(() => {
                    if (disposed) return;
                    setConnState("connected");
                    if (!activeMatchIdRef.current) {
                        void recoverActiveMatchIfMissing(playerId, () => disposed);
                    }
                });
            })
            .catch((err) => {
                if (!disposed) {
                    console.warn("SignalR connection/join failed:", err);
                    setConnState("disconnected");
                }
            });

        return () => {
            disposed = true;
            if (hubRef.current === connection) {
                hubRef.current = null;
            }
            connection.stop().catch(() => { });
        };
    }, [
        activeChannelCode,
        playerId,
        hubRestartSeq,
        triggerCinematic,
        pushTaunt,
        receiveChatMessage,
        clearTableChat,
        setChatMessages,
        setUnreadChat,
        setDrawerTab,
        setRoleModalOpen,
        setRouletteState,
        applyReconnectSnapshot,
        recoverActiveMatchIfMissing,
        syncMiniGameState,
        syncAuxStates,
        resetChannelVersions,
        acceptVersion,
    ]);

    function handleManualReconnect() {
        soundEngine.playClick();
        setConnState("reconnecting");
        setHubRestartSeq((s) => s + 1);
        if (activeMatchIdRef.current && playerId) {
            matchApi.reconnect(activeMatchIdRef.current, playerId).then((snap) => applyReconnectSnapshot(snap)).catch(() => { });
        } else if (activeRoomCodeRef.current && playerId) {
            void recoverActiveMatchIfMissing(playerId);
        }
    }

    function resetToHome() {
        soundEngine.playClick();
        safeRemoveStorage(LAST_MATCH_ID_KEY);
        safeRemoveStorage(LAST_ROOM_ID_KEY);
        resetOverlays();
        resetChat();
        syncSeqRef.current += 1;
        auxSyncSeqRef.current += 1;
        resetChannelVersions(0);
        activeMatchIdRef.current = null;
        activeRoomCodeRef.current = null;
        lastRoundRef.current = 0;
        lastBetrayalCountRef.current = 0;
        victoryShownRef.current = false;
        setError(null);
        setSessionMeta(null);
        setMatchOverview(null);
        setPhaseTimer(null);
        setShowLeaderboard(false);
        setEnteredGrandReveal(false);
        clearMiniGameStates();
        setSocialPublic(null);
        setSocialPrivate(null);
        setRolePrivate(null);
        setGrandReveal(null);
        setRoom(null);
    }

    function handleAfterMiniGameRound() {
        soundEngine.playClick();
        setError(null);
        if (matchOverview?.isMultiRound) {
            if (grandReveal && grandReveal.phase !== 0) {
                setEnteredGrandReveal(true);
                return;
            }
            matchApi.getOverview(matchOverview.matchId).then((o) => {
                if (acceptVersion("overview", o)) setMatchOverview(o);
            }).catch(() => { });
            syncAuxStates(matchOverview.matchId, playerId);
            setShowLeaderboard(true);
            return;
        }
        resetToHome();
    }

    async function handleToggleAutoTimers(enabled: boolean) {
        if (!matchOverview) return;
        setError(null);
        try {
            const updated = await matchApi.toggleTimers(matchOverview.matchId, enabled);
            if (acceptVersion("timer", updated)) setPhaseTimer(updated);
        } catch (err) {
            setError(err instanceof Error ? err.message : "خطا");
        }
    }

    async function handleCreateRoom() {
        if (!displayName.trim() || loading || !playerId) return;
        soundEngine.playReady();
        setError(null);
        setLoading(true);
        try {
            const created = await roomApi.createRoom(playerId, displayName.trim());
            safeSetStorage(LAST_ROOM_ID_KEY, created.id);
            setRoom(created);
            setSessionMeta({ roomId: created.id, roomCode: created.code, hostPlayerId: created.hostPlayerId });
        } catch (err) {
            setError(err instanceof Error ? err.message : "خطا در ساخت اتاق");
        } finally {
            setLoading(false);
        }
    }

    async function handleJoinRoom() {
        if (!joinCode.trim() || !displayName.trim() || loading || !playerId) return;
        soundEngine.playReady();
        setError(null);
        setLoading(true);
        try {
            const joined = await roomApi.joinRoom(joinCode.trim(), playerId, displayName.trim());
            safeSetStorage(LAST_ROOM_ID_KEY, joined.id);
            setRoom(joined);
            setSessionMeta({ roomId: joined.id, roomCode: joined.code, hostPlayerId: joined.hostPlayerId });
        } catch (err) {
            setError(err instanceof Error ? err.message : "خطا در ورود به اتاق");
        } finally {
            setLoading(false);
        }
    }

    async function handleLeaveRoom() {
        if (!room || loading) return;
        soundEngine.playClick();
        setError(null);
        setLoading(true);
        try {
            await roomApi.leaveRoom(room.id);
            resetToHome();
        } catch (err) {
            setError(err instanceof Error ? err.message : "خطا در خروج از اتاق");
        } finally {
            setLoading(false);
        }
    }

    async function handleToggleReady() {
        if (!room || loading) return;
        const me = room.players.find((p) => p.playerId === playerId);
        if (!me) return;
        if (me.status !== 2) soundEngine.playReady();
        else soundEngine.playClick();
        setError(null);
        setLoading(true);
        try {
            const updated = await roomApi.setReady(room.id, playerId, me.status !== 2);
            setRoom(updated);
        } catch (err) {
            setError(err instanceof Error ? err.message : "خطا");
        } finally {
            setLoading(false);
        }
    }

    async function handleStartMatch() {
        if (!room || loading) return;
        soundEngine.playReady();
        setError(null);
        setLoading(true);
        try {
            const started = await roomApi.startRoom(
                room.id,
                playerId,
                selectedMiniGame,
                isMultiRoundMode,
                autoTimersEnabled,
                totalRounds
            );
            setRoom(started);
            if (!activeMatchIdRef.current) {
                await recoverActiveMatchIfMissing(playerId);
            }
        } catch (err) {
            setError(err instanceof Error ? err.message : "خطا در شروع مسابقه");
            const recovered = await recoverActiveMatchIfMissing(playerId);
            if (!recovered) {
                roomApi.getRoom(room.id).then((latest) => {
                    if (latest) setRoom(latest);
                }).catch(() => { });
            }
        } finally {
            setLoading(false);
        }
    }

    if (restoringSession) {
        return (
            <div className= "app-shell" >
            <div className="card" style = {{ textAlign: "center" }
    }> در حال اتصال...</div>
        </div>
        );
}

const activeHostId = sessionMeta?.hostPlayerId ?? room?.hostPlayerId;
const isHost = activeHostId === playerId;
const isMultiRound = matchOverview?.isMultiRound ?? false;
const isFinalRound =
    isMultiRound &&
    matchOverview !== null &&
    matchOverview.currentRoundNumber >= matchOverview.totalRounds;
const isPaused = matchOverview?.status === 8;
const isChatAllowed = matchOverview?.isChatAllowed ?? false;
const chatChannel = matchOverview?.chatChannel === "table" ? "table" : "room";
const roundLabel =
    matchOverview && matchOverview.isMultiRound
        ? `راند ${matchOverview.currentRoundNumber}/${matchOverview.totalRounds}`
        : undefined;
const roundKey = matchOverview
    ? `${matchOverview.matchId}-${matchOverview.currentRoundNumber}-${matchOverview.currentMiniGame}`
    : "single";

const arenaTheme: ArenaTheme = (() => {
    if (grandReveal?.phase === 2) return "victory";
    if (ftsState) return "spy";
    if (fakeItState) return "fakeit";
    if (whoWouldState) return "whowould";
    if (arcadePublic) {
        switch (arcadePublic.state.gameKind) {
            case 4: return "duel";
            case 5: return "bomb";
            case 6: return "auction";
            case 7: return "sheriff";
            case 8: return "minority";
            case 9: return "court";
            case 10: return "heist";
            case 11: return "standoff";
            case 12: return "pirate";
            case 13: return "swap";
            case 14: return "chalice";
            case 15: return "elevator";
            default: return "party";
        }
    }
    return "party";
})();

const renderWithChrome = (gameView: ReactNode, showDrawers: boolean) => (
    <>
    <AnimatedArenaBackdrop theme= { arenaTheme } />
    <GameFxLayer />
    < LiveTauntToasts taunts = { taunts } />
        <VideoCinematicOverlay cinematic={ cinematic } onFinish = { closeCinematic } />
            <ChaosRouletteModal
                roundNumber={ rouletteState?.roundNumber ?? 1}
totalRounds = { rouletteState?.totalRounds ?? totalRounds}
targetMiniGame = { rouletteState?.miniGame ?? null}
twist = { rouletteState?.twist ?? 0}
twistLabel = { rouletteState?.twistLabel ?? ""}
onComplete = { closeRoulette }
    />
    <RoleRevealModal
                role={ rolePrivate }
open = { roleModalOpen && !cinematic && !rouletteState}
onClose = {() => setRoleModalOpen(false)}
            />
{
    matchOverview && (
        <ChatDrawerModal
                    open={ chatOpen }
    onClose = {() => setChatOpen(false)
}
matchId = { matchOverview.matchId }
playerId = { playerId }
messages = { chatMessages }
isAllowed = { isChatAllowed }
channel = { chatChannel }
label = { matchOverview.chatLabelFa }
    />
            )}

{
    matchOverview && (matchOverview.status !== 7 || grandReveal?.phase === 1) && (
        <PhaseTimerBar
                    matchId={ matchOverview.matchId }
    playerId = { playerId }
    characterKey = { rolePrivate?.characterKey }
    timer = { phaseTimer }
    isHost = { isHost }
    isPaused = { isPaused }
    connState = { connState }
    isChatAllowed = { isChatAllowed }
    unreadChatCount = { unreadChat }
    onOpenChat = {() => setChatOpen(true)
}
onToggleTimers = { handleToggleAutoTimers }
onOpenRoleModal = { rolePrivate?() => setRoleModalOpen(true): undefined }
onManualReconnect = { handleManualReconnect }
    />
            )}

{
    matchOverview && (matchOverview.status !== 7 || grandReveal?.phase === 1) && (
        <div
                    className="app-shell"
    style = {{
        paddingTop: 0,
            paddingBottom: 4,
                display: "flex",
                    flexDirection: "row",
                        alignItems: "center",
                            justifyContent: "space-between",
                                gap: 6,
                                    flexWrap: "wrap",
                    }
}
                >
    <div style={ { display: "flex", alignItems: "center", gap: 6 } }>
        <QuickRulesButton miniGame={ matchOverview.currentMiniGame } />
            < span style = {{ fontSize: 11, color: "var(--muted)" }}> قوانین سریع </span>
                </div>
                < div style = {{ display: "flex", alignItems: "center", gap: 6 }}>
                    <button
                            type="button"
className = "icon-btn"
aria-pressed={ prefs.reducedMotion }
aria-label="تغییر وضعیت انیمیشن‌ها"
onClick = {() => {
    soundEngine.playClick();
    toggleReducedMotion();
}}
style = {{ fontSize: 11, padding: "4px 8px" }}
                        >
{ prefs.reducedMotion ? "⏸ انیمیشن خاموش" : "✨ انیمیشن روشن" }
    </button>
    < button
type = "button"
className = "icon-btn"
aria-pressed={ prefs.lowEffects }
aria-label="تغییر وضعیت افکت‌های پس‌زمینه"
onClick = {() => {
    soundEngine.playClick();
    toggleLowEffects();
}}
style = {{ fontSize: 11, padding: "4px 8px" }}
                        >
{ prefs.lowEffects ? "🔋 افکت کم" : "🎨 افکت کامل" }
    </button>
    </div>
    </div>
            )}
{
    error && (
        <div className="app-shell" style = {{ paddingBottom: 0 }
}>
    <div
                        className="error-box"
style = {{ display: "flex", alignItems: "center", justifyContent: "space-between", gap: 8 }}
                    >
    <span>{ error } </span>
    < button
type = "button"
onClick = {() => setError(null)}
aria-label="بستن خطا"
style = {{
    background: "transparent",
        border: "none",
            color: "inherit",
                cursor: "pointer",
                    fontWeight: 900,
                        padding: "0 4px",
                            }}
                        >
                            ✖
</button>
    </div>
    </div>
            )}

{ gameView }

{
    showDrawers && matchOverview && isMultiRound && (rolePrivate || socialPublic?.isEnabled) && (
        <div className="app-shell" style = {{ paddingTop: 0 }
}>
    <div className={ rolePrivate && socialPublic?.isEnabled ? "dual-action-grid" : "stack-action" }>
    { rolePrivate && (
            <button
                                className={ `btn ${drawerTab === "role" ? "btn-primary" : "btn-dark"}` }
style = {{ fontSize: 12, padding: "10px 8px" }}
onClick = {() => {
    soundEngine.playClick();
    setDrawerTab((t) => (t === "role" ? "none" : "role"));
}}
                            >
{ drawerTab === "role"
    ? "بستن ✖"
    : `🎭 ${rolePrivate.characterNameFa} (${rolePrivate.usesRemaining})`}
</button>
                        )}

{
    socialPublic?.isEnabled && (
        <button
                                className={ `btn ${drawerTab === "social" ? "btn-primary" : "btn-dark"}` }
    style = {{ fontSize: 12, padding: "10px 8px" }
}
onClick = {() => {
    soundEngine.playClick();
    setDrawerTab((t) => (t === "social" ? "none" : "social"));
}}
                            >
{ drawerTab === "social" ? "بستن ✖" : "🤝 اتحاد / کارت"}
</button>
                        )}
</div>

{
    drawerTab === "role" && rolePrivate && (
        <RoleAndMissionPanel
                            playerId={ playerId }
    players = { matchOverview.leaderboard }
    roleState = { rolePrivate }
    onRoleUpdated = {(u) => setRolePrivate(u)
}
                        />
                    )}

{
    drawerTab === "social" && socialPublic && (
        <SocialPanel
                            playerId={ playerId }
    isHost = { isHost }
    isMatchCompleted = { matchOverview.status === 7 }
    players = { matchOverview.leaderboard }
    publicState = { socialPublic }
    privateState = { socialPrivate }
        />
                    )
}
</div>
            )}
</>
    );

if (matchOverview && grandReveal && grandReveal.phase !== 0 && enteredGrandReveal) {
    return renderWithChrome(
        <GrandRevealView
                playerId={ playerId }
                isHost = { isHost }
                overview = { matchOverview }
                grandReveal = { grandReveal }
                rolePrivate = { rolePrivate }
                onExitToHome = { resetToHome }
        />,
        false
    );
}

if (matchOverview && showLeaderboard) {
    return renderWithChrome(
        <MatchLeaderboardView
                playerId={ playerId }
                isHost = { isHost }
                overview = { matchOverview }
                socialPublic = { socialPublic }
                socialPrivate = { socialPrivate }
                rolePrivate = { rolePrivate }
                onRoleUpdated = {(u) => setRolePrivate(u)}
onExitToHome = { resetToHome }
    />,
    false
        );
    }

if (ftsState) {
    return renderWithChrome(
        <FindTheSpyView
                key={`fts-${roundKey}`}
playerId = { playerId }
isHost = { isHost }
publicState = { ftsState }
privateInfo = { ftsPrivate }
chatMessages = { chatMessages }
isChatAllowed = { isChatAllowed }
isMultiRound = { isMultiRound }
isFinalRound = { isFinalRound }
roundLabel = { roundLabel }
onExitToLobby = { handleAfterMiniGameRound }
    />,
    true
        );
    }

if (fakeItState) {
    return renderWithChrome(
        <FakeItView
                key={`fake-${roundKey}`}
playerId = { playerId }
isHost = { isHost }
publicState = { fakeItState }
isMultiRound = { isMultiRound }
isFinalRound = { isFinalRound }
roundLabel = { roundLabel }
onExitToLobby = { handleAfterMiniGameRound }
    />,
    true
        );
    }

if (whoWouldState) {
    return renderWithChrome(
        <WhoWouldView
                key={`ww-${roundKey}`}
playerId = { playerId }
isHost = { isHost }
publicState = { whoWouldState }
isMultiRound = { isMultiRound }
isFinalRound = { isFinalRound }
roundLabel = { roundLabel }
onExitToLobby = { handleAfterMiniGameRound }
    />,
    true
        );
    }

if (arcadePublic) {
    return renderWithChrome(
        <PartyArcadeView
                key={`arc-${roundKey}`}
playerId = { playerId }
isHost = { isHost }
publicState = { arcadePublic }
privateState = { arcadePrivate }
chatMessages = { chatMessages }
isChatAllowed = { isChatAllowed }
chatChannel = { matchOverview?.chatChannel ?? "none"}
chatLabelFa = { matchOverview?.chatLabelFa ?? null}
isMultiRound = { isMultiRound }
isFinalRound = { isFinalRound }
roundLabel = { roundLabel }
twistLabel = { matchOverview?.currentTwistLabel }
onExitToLobby = { handleAfterMiniGameRound }
    />,
    true
        );
    }

if (!room) {
    return (
        <>
        <AnimatedArenaBackdrop theme= "party" />
        <GameFxLayer />
        < VideoCinematicOverlay cinematic = { cinematic } onFinish = { closeCinematic } />
            <HomeScreen
                    displayName={ displayName }
    onDisplayNameChange = { setDisplayName }
    joinCode = { joinCode }
    onJoinCodeChange = { setJoinCode }
    loading = { loading }
    error = { error }
    onCreateRoom = { handleCreateRoom }
    onJoinRoom = { handleJoinRoom }
        />
        </>
        );
}

return (
    <>
    <AnimatedArenaBackdrop theme= "party" />
    <GameFxLayer />
    < RoomLobbyScreen
room = { room }
playerId = { playerId }
isHost = { isHost }
connState = { connState }
loading = { loading }
error = { error }
isMultiRoundMode = { isMultiRoundMode }
onMultiRoundChange = { setIsMultiRoundMode }
totalRounds = { totalRounds }
onTotalRoundsChange = { setTotalRounds }
autoTimersEnabled = { autoTimersEnabled }
onAutoTimersChange = { setAutoTimersEnabled }
selectedMiniGame = { selectedMiniGame }
onSelectedMiniGameChange = { setSelectedMiniGame }
onToggleReady = { handleToggleReady }
onStartMatch = { handleStartMatch }
onLeaveRoom = { handleLeaveRoom }
onManualReconnect = { handleManualReconnect }
    />
    </>
    );
}