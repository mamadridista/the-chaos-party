export type CinematicSoundKind =
  | "match-start"
  | "spy-intro"
  | "fake-it-intro"
  | "who-would-intro"
  | "betrayal"
  | "victory";

const MUTE_KEY = "chaos_party_sfx_muted_v1";

class GameSoundEngine {
  private ctx: AudioContext | null = null;
  private muted: boolean;

  constructor() {
    let saved = false;
    try {
      saved = localStorage.getItem(MUTE_KEY) === "1";
    } catch {
      saved = false;
    }
    this.muted = saved;
  }

  public isMuted(): boolean {
    return this.muted;
  }

  public setMuted(mute: boolean): void {
    this.muted = mute;
    try {
      localStorage.setItem(MUTE_KEY, mute ? "1" : "0");
    } catch {
      // ignore
    }
  }

  public vibrate(pattern: number | number[]): void {
    try {
      if (typeof navigator !== "undefined" && navigator.vibrate) {
        navigator.vibrate(pattern);
      }
    } catch {
      // ignore
    }
  }

  private getContext(): AudioContext | null {
    if (this.muted || typeof window === "undefined") return null;
    try {
      const AudioCtx =
        window.AudioContext ||
        (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
      if (!AudioCtx) return null;
      if (!this.ctx) this.ctx = new AudioCtx();
      if (this.ctx.state === "suspended") this.ctx.resume().catch(() => {});
      return this.ctx;
    } catch {
      return null;
    }
  }

  private tone(
    freqStart: number,
    freqEnd: number,
    duration: number,
    type: OscillatorType = "triangle",
    volume = 0.14,
    delay = 0
  ): void {
    const ctx = this.getContext();
    if (!ctx) return;

    const now = ctx.currentTime + delay;
    const osc = ctx.createOscillator();
    const gain = ctx.createGain();
    osc.type = type;
    osc.frequency.setValueAtTime(freqStart, now);
    if (freqEnd !== freqStart) {
      osc.frequency.exponentialRampToValueAtTime(Math.max(30, freqEnd), now + duration);
    }

    gain.gain.setValueAtTime(0.0001, now);
    gain.gain.linearRampToValueAtTime(volume, now + 0.015);
    gain.gain.exponentialRampToValueAtTime(0.0001, now + duration);

    osc.connect(gain);
    gain.connect(ctx.destination);
    osc.start(now);
    osc.stop(now + duration + 0.02);
  }

  public playClick(): void {
    this.tone(440, 690, 0.07, "sine", 0.1);
    this.vibrate(12);
  }

  public playReady(): void {
    this.tone(523.25, 523.25, 0.1, "triangle", 0.13, 0);
    this.tone(783.99, 900, 0.16, "triangle", 0.15, 0.08);
    this.vibrate(20);
  }

  public playCoin(): void {
    this.tone(987, 1318, 0.09, "sine", 0.12, 0);
    this.tone(1318, 1760, 0.14, "sine", 0.12, 0.07);
    this.vibrate(15);
  }

  public playBoom(): void {
    this.tone(150, 38, 0.45, "sawtooth", 0.2, 0);
    this.tone(95, 32, 0.55, "square", 0.14, 0.05);
    this.vibrate([45, 30, 80]);
  }

  public playChat(): void {
    this.tone(660, 820, 0.06, "sine", 0.07);
  }

  public playTick(urgent = false): void {
    this.tone(urgent ? 940 : 620, urgent ? 720 : 520, 0.06, "square", urgent ? 0.08 : 0.04);
    if (urgent) this.vibrate(18);
  }

  public playCinematic(kind: CinematicSoundKind): void {
    switch (kind) {
      case "match-start":
        this.tone(196, 392, 0.26, "sawtooth", 0.12, 0);
        this.tone(261.6, 523.25, 0.22, "triangle", 0.14, 0.16);
        this.tone(523.25, 783.99, 0.45, "sawtooth", 0.14, 0.34);
        break;
      case "spy-intro":
        this.tone(140, 75, 0.4, "sawtooth", 0.14, 0);
        this.tone(920, 880, 0.2, "sine", 0.11, 0.26);
        break;
      case "fake-it-intro":
        this.tone(392, 523, 0.12, "triangle", 0.13, 0);
        this.tone(523, 784, 0.24, "sine", 0.15, 0.12);
        break;
      case "who-would-intro":
        this.tone(330, 440, 0.14, "triangle", 0.13, 0);
        this.tone(587, 880, 0.3, "triangle", 0.15, 0.16);
        break;
      case "betrayal":
        this.playBoom();
        break;
      case "victory":
        this.tone(523.25, 523.25, 0.14, "triangle", 0.15, 0);
        this.tone(659.25, 659.25, 0.14, "triangle", 0.15, 0.13);
        this.tone(783.99, 783.99, 0.16, "triangle", 0.16, 0.26);
        this.tone(1046.5, 1046.5, 0.52, "triangle", 0.18, 0.4);
        this.vibrate([30, 40, 60]);
        break;
    }
  }
}

export const soundEngine = new GameSoundEngine();
