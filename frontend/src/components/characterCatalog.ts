export type AvatarMood = "idle" | "happy" | "panic" | "sleep" | "angry" | "victory";

export interface CartoonCharacter {
  id: string;
  nameFa: string;
  nameEn: string;
  rarity: "افسانه‌ای" | "حماسی" | "ویژه";
  trait: string;
  description: string;
  glowColor: string;
  imageUrl: string;
  stats: {
    bluff: number;
    iq: number;
    chaos: number;
  };
}

export const CARTOON_CHARACTERS: CartoonCharacter[] = [
  {
    id: "detective_cat",
    nameFa: "کارآگاه گربه",
    nameEn: "Detective Cat",
    rarity: "حماسی",
    trait: "🔍 حس ششم قوی",
    description: "هیچ دروغی از زیر ذره‌بین تیزش در نمی‌رود!",
    glowColor: "#38bdf8",
    imageUrl: "/assets/characters/detective_cat.webp",
    stats: { bluff: 74, iq: 96, chaos: 62 },
  },
  {
    id: "chaos_fox",
    nameFa: "روباه آشوب",
    nameEn: "Chaos Fox",
    rarity: "افسانه‌ای",
    trait: "🎭 سلطان بلوف",
    description: "با عینک دودی و پوزخند مرموز، بازی را به هم می‌ریزد.",
    glowColor: "#f97316",
    imageUrl: "/assets/characters/chaos_fox.webp",
    stats: { bluff: 97, iq: 84, chaos: 94 },
  },
  {
    id: "trickster_bunny",
    nameFa: "بانی شیاد",
    nameEn: "Trickster Bunny",
    rarity: "حماسی",
    trait: "🎩 شعبده‌باز مکار",
    description: "همیشه یک کارت مخفی توی آستینش قایم کرده!",
    glowColor: "#c084fc",
    imageUrl: "/assets/characters/trickster_bunny.webp",
    stats: { bluff: 92, iq: 80, chaos: 91 },
  },
  {
    id: "cool_bear",
    nameFa: "خرس گنگ",
    nameEn: "Cool Bear",
    rarity: "ویژه",
    trait: "🎧 اعصاب پولادین",
    description: "خونسرد و باحال؛ وسط شدیدترین بحران‌ها هم لبخند می‌زند.",
    glowColor: "#22c55e",
    imageUrl: "/assets/characters/cool_bear.webp",
    stats: { bluff: 68, iq: 78, chaos: 72 },
  },
  {
    id: "wise_owl",
    nameFa: "جغد فیلسوف",
    nameEn: "Wise Owl",
    rarity: "ویژه",
    trait: "📚 تحلیلگر دقیق",
    description: "همه سرنخ‌ها را در دفترچه‌اش تحلیل می‌کند.",
    glowColor: "#0ea5e9",
    imageUrl: "/assets/characters/wise_owl.webp",
    stats: { bluff: 65, iq: 98, chaos: 58 },
  },
  {
    id: "masked_raccoon",
    nameFa: "راکون نقاب‌دار",
    nameEn: "Masked Raccoon",
    rarity: "افسانه‌ای",
    trait: "🍕 خرابکار زیرک",
    description: "آماده خیانت در ثانیه آخر و دزدیدن امتیازها!",
    glowColor: "#4ade80",
    imageUrl: "/assets/characters/masked_raccoon.webp",
    stats: { bluff: 89, iq: 82, chaos: 98 },
  },
  {
    id: "boss_lion",
    nameFa: "شیر لیدر",
    nameEn: "Boss Lion",
    rarity: "افسانه‌ای",
    trait: "👑 سلطان مهمانی",
    description: "با تاج طلایی آمده تا کاپ قهرمانی را ببرد.",
    glowColor: "#facc15",
    imageUrl: "/assets/characters/boss_lion.webp",
    stats: { bluff: 84, iq: 86, chaos: 85 },
  },
  {
    id: "secret_penguin",
    nameFa: "پنگوئن مخفی",
    nameEn: "Secret Penguin",
    rarity: "حماسی",
    trait: "🕶️ مأمور ویژه",
    description: "کت‌وشلوار رسمی، بیسیم مخفی و عملیات فوق‌سری!",
    glowColor: "#60a5fa",
    imageUrl: "/assets/characters/secret_penguin.webp",
    stats: { bluff: 91, iq: 90, chaos: 74 },
  },
  {
    id: "party_monkey",
    nameFa: "میمون پارتی",
    nameEn: "Party Monkey",
    rarity: "حماسی",
    trait: "🎉 بمب انرژی",
    description: "جشن، شیپور و کانفتی؛ هرجا باشد سروصدا به پاست!",
    glowColor: "#ec4899",
    imageUrl: "/assets/characters/party_monkey.webp",
    stats: { bluff: 76, iq: 72, chaos: 99 },
  },
  {
    id: "drama_llama",
    nameFa: "لاما دراماتیک",
    nameEn: "Drama Llama",
    rarity: "ویژه",
    trait: "🍬 ملکه حاشیه",
    description: "با آدامس بادکنکی و یک جمله همه را به جان هم می‌اندازد!",
    glowColor: "#f472b6",
    imageUrl: "/assets/characters/drama_llama.webp",
    stats: { bluff: 88, iq: 75, chaos: 93 },
  },
];

const AVATAR_MAP_KEY = "chaos_party_player_avatars_v2";

function readAvatarMap(): Record<string, string> {
  try {
    const raw = localStorage.getItem(AVATAR_MAP_KEY);
    return raw ? (JSON.parse(raw) as Record<string, string>) : {};
  } catch {
    return {};
  }
}

export function setPlayerCharacterId(playerId: string, characterId: string): void {
  try {
    const map = readAvatarMap();
    map[playerId] = characterId;
    localStorage.setItem(AVATAR_MAP_KEY, JSON.stringify(map));
  } catch {
    // ignore storage errors
  }
}

export function getPlayerCharacterId(playerId: string): string {
  const map = readAvatarMap();
  const saved = map[playerId];
  if (saved && CARTOON_CHARACTERS.some((c) => c.id === saved)) return saved;
  let hash = 0;
  for (let i = 0; i < playerId.length; i++) {
    hash = (hash * 31 + playerId.charCodeAt(i)) | 0;
  }
  return CARTOON_CHARACTERS[Math.abs(hash) % CARTOON_CHARACTERS.length].id;
}

export function getCharacterById(characterId: string): CartoonCharacter {
  return CARTOON_CHARACTERS.find((c) => c.id === characterId) ?? CARTOON_CHARACTERS[0];
}
