const rawApiBase = (import.meta.env.VITE_API_BASE_URL ?? "").trim();
export const API_BASE_URL = rawApiBase.replace(/\/+$/, "");

function getSlotSuffix(): string {
    if (typeof window === "undefined") return "";
    const slot = new URLSearchParams(window.location.search).get("slot");
    return slot ? `_${slot.trim()}` : "";
}

function getStorageKey(): string {
    return `chaos_party_auth_session_v3${getSlotSuffix()}`;
}

function getTelegramInitData(): string | undefined {
    if (typeof window === "undefined") return undefined;
    const tg = (
        window as unknown as {
            Telegram?: { WebApp?: { initData?: string } };
        }
    ).Telegram?.WebApp;
    const raw = tg?.initData?.trim();
    return raw && raw.length > 0 ? raw : undefined;
}

export interface AuthSession {
    playerId: string;
    displayName: string;
    token: string;
    isTelegramVerified: boolean;
}

let cachedSession: AuthSession | null = null;
let pendingInit: { isTelegram: boolean; promise: Promise<AuthSession> } | null = null;

export function readStoredSession(): AuthSession | null {
    if (cachedSession) return cachedSession;
    try {
        const raw = localStorage.getItem(getStorageKey());
        if (!raw) return null;
        const parsed = JSON.parse(raw) as AuthSession;
        if (parsed && parsed.playerId && parsed.token) {
            cachedSession = parsed;
            return parsed;
        }
    } catch {
        // ignore storage errors
    }
    return null;
}

function saveStoredSession(session: AuthSession): void {
    cachedSession = session;
    try {
        localStorage.setItem(getStorageKey(), JSON.stringify(session));
    } catch {
        // ignore storage errors
    }
}

export function clearStoredSession(): void {
    cachedSession = null;
    try {
        localStorage.removeItem(getStorageKey());
    } catch {
        // ignore storage errors
    }
}

export function getAuthToken(): string | null {
    return readStoredSession()?.token ?? null;
}

export async function ensureAuthSession(
    preferredDisplayName?: string,
    telegramInitData?: string
): Promise<AuthSession> {
    const isTelegram = Boolean(telegramInitData && telegramInitData.trim().length > 0);

    // اگر یک درخواست هم‌نوع در حال اجراست از آن استفاده کن؛ اما درخواست تلگرام را با مهمان ادغام نکن
    if (pendingInit && pendingInit.isTelegram === isTelegram) {
        return pendingInit.promise;
    }

    const run = (async () => {
        const existing = readStoredSession();
        const headers: Record<string, string> = { "Content-Type": "application/json" };
        if (existing?.token && !isTelegram) {
            headers.Authorization = `Bearer ${existing.token}`;
        }

        const res = await fetch(`${API_BASE_URL}/api/auth/session`, {
            method: "POST",
            headers,
            body: JSON.stringify({
                displayName: preferredDisplayName ?? existing?.displayName ?? "Player",
                telegramInitData: isTelegram ? telegramInitData!.trim() : null,
            }),
        });

        if (!res.ok) {
            const errBody = await res.json().catch(() => ({}));
            throw new Error(errBody.error ?? `Auth failed (${res.status})`);
        }

        const issued = (await res.json()) as AuthSession;
        saveStoredSession(issued);
        return issued;
    })();

    pendingInit = { isTelegram, promise: run };

    try {
        return await run;
    } finally {
        if (pendingInit?.promise === run) {
            pendingInit = null;
        }
    }
}

export async function authFetch(path: string, init: RequestInit = {}): Promise<Response> {
    let session = readStoredSession();
    if (!session?.token) {
        session = await ensureAuthSession(undefined, getTelegramInitData());
    }

    const headers = new Headers(init.headers);
    headers.set("Authorization", `Bearer ${session.token}`);

    const url = `${API_BASE_URL}${path.startsWith("/") ? path : `/${path}`}`;
    const res = await fetch(url, { ...init, headers });

    if (res.status === 401) {
        // فقط اگر داده احراز هویت تلگرام موجود باشد، می‌توان هویت یکسان را با اطمینان بازیابی کرد.
        // برای بازیکن مهمان، هرگز نباید با پاک‌کردن نشست و ساخت PlayerId جدید، هویت قبلی را از بین برد.
        const tgInitData = getTelegramInitData();
        if (tgInitData) {
            try {
                const fresh = await ensureAuthSession(session.displayName, tgInitData);
                if (fresh.playerId === session.playerId) {
                    headers.set("Authorization", `Bearer ${fresh.token}`);
                    return fetch(url, { ...init, headers });
                }
            } catch {
                // fallback to returning original 401 response
            }
        }
    }

    return res;
}

export async function handleApiResponse<T>(res: Response): Promise<T> {
    if (!res.ok) {
        const body = await res.json().catch(() => ({}));
        throw new Error(body.error ?? `Request failed (${res.status})`);
    }
    return res.json() as Promise<T>;
}