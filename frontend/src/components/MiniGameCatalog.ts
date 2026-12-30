import type { PermanentCharacterRole } from "../types/arcade";
import type { ActiveMiniGameType } from "../types/room";
import type { CinematicType } from "./VideoCinematicOverlay";

export interface MiniGameMeta {
  id: ActiveMiniGameType;
  titleFa: string;
  shortFa: string;
  emoji: string;
  taglineFa: string;
  cinematic: CinematicType;
}

export const ALL_MINI_GAMES: MiniGameMeta[] = [
  { id: 1, titleFa: "🕵️ جاسوس کیه؟ (Find the Spy)", shortFa: "🕵️ جاسوس", emoji: "🕵️", taglineFa: "سرنخ بده، بلوف بزن و جاسوس رو شکار کن!", cinematic: "spy-intro" },
  { id: 2, titleFa: "🎭 بلوف بساز (Fake It)", shortFa: "🎭 Fake It", emoji: "🎭", taglineFa: "قانع‌کننده‌ترین دروغ رو بساز و بقیه رو گول بزن!", cinematic: "fake-it-intro" },
  { id: 3, titleFa: "👉 کی بیشتر؟ (Who Would?)", shortFa: "👉 Who Would", emoji: "👉", taglineFa: "نورافکن روی کی می‌افته؟ رأی مخفی بده!", cinematic: "who-would-intro" },
  { id: 4, titleFa: "🤝 دوراهی طمع (Split or Steal)", shortFa: "🤝 دوراهی طمع", emoji: "🤝", taglineFa: "اعتماد می‌کنی یا کل صندوق رو می‌دزدی؟", cinematic: "betrayal" },
  { id: 5, titleFa: "💣 بمب ساعتی (Hot Potato)", shortFa: "💣 بمب ساعتی", emoji: "💣", taglineFa: "فیتیله روشنه! سریع بمب رو بنداز بغل رقیبت!", cinematic: "match-start" },
  { id: 6, titleFa: "🔨 حراج آشوب (Blind Auction)", shortFa: "🔨 حراج آشوب", emoji: "🔨", taglineFa: "پیشنهاد مخفی روی صندوق‌های گنج و تله!", cinematic: "fake-it-intro" },
  { id: 7, titleFa: "🤠 کلانتر و قاچاقچی", shortFa: "🤠 کلانتر", emoji: "🤠", taglineFa: "چمدان قاچاق رد کن یا مچ متخلف‌ها رو بگیر!", cinematic: "spy-intro" },
  { id: 8, titleFa: "⚖️ تله اکثریت (Minority Rule)", shortFa: "⚖️ تله اکثریت", emoji: "⚖️", taglineFa: "فقط اقلیت برنده‌ست! بقیه رو گمراه کن!", cinematic: "who-would-intro" },
  { id: 9, titleFa: "👨‍⚖️ دادگاه پارتی (Chaos Court)", shortFa: "👨‍⚖️ دادگاه", emoji: "👨‍⚖️", taglineFa: "دفاعیه خنده‌دار بنویس و هیئت‌منصفه رو قانع کن!", cinematic: "who-would-intro" },
  { id: 10, titleFa: "🏦 سرقت بانکی (Heist Crew)", shortFa: "🏦 سرقت بانکی", emoji: "🏦", taglineFa: "قبل رسیدن پلیس با غنیمت فرار کن یا طمع کن!", cinematic: "match-start" },
  { id: 11, titleFa: "🔫 نشانه‌گیری نهایی", shortFa: "🔫 دوئل", emoji: "🔫", taglineFa: "شلیک، سپر یا غارت صندوق وسط میدان!", cinematic: "betrayal" },
  { id: 12, titleFa: "🏴‍☠️ تقسیم غنیمت (Pirate's Split)", shortFa: "🏴‍☠️ تقسیم غنیمت", emoji: "🏴‍☠️", taglineFa: "۱۰۰ سکه رو تقسیم کن یا علیه کاپیتان شورش کن!", cinematic: "betrayal" },
  { id: 13, titleFa: "🎁 تعویض مرموز (Mystery Swap)", shortFa: "🎁 تعویض مرموز", emoji: "🎁", taglineFa: "پوکرفیس بگیر؛ صندوقت رو نگه دار یا عوض کن!", cinematic: "fake-it-intro" },
  { id: 14, titleFa: "🍷 جام زهر (Poisoned Chalice)", shortFa: "🍷 جام زهر", emoji: "🍷", taglineFa: "نبرد روانی ۱ به ۱: می‌نوشی یا جام‌ها رو عوض می‌کنی؟", cinematic: "spy-intro" },
  { id: 15, titleFa: "🛗 آسانسور سقوط", shortFa: "🛗 آسانسور", emoji: "🛗", taglineFa: "ظرفیت محدوده! بمونی امتیاز بالا، شلوغ بشه سقوط!", cinematic: "match-start" },
];

export function getMiniGameMeta(id: ActiveMiniGameType): MiniGameMeta {
  return ALL_MINI_GAMES.find((g) => g.id === id) ?? ALL_MINI_GAMES[0];
}

export interface RoleEncyclopediaEntry {
  role: PermanentCharacterRole;
  characterKey: string;
  nameFa: string;
  roleTitleFa: string;
  powerFa: string;
  passiveFa: string;
}

export const ROLE_ENCYCLOPEDIA: RoleEncyclopediaEntry[] = [
  { role: 1, characterKey: "detective_cat", nameFa: "کارآگاه گربه", roleTitleFa: "بازرس", powerFa: "🔍 افشای مخفی نقش و مأموریت ۱ بازیکن", passiveFa: "حدس درست در افشای پایانی +۲۵ CP" },
  { role: 2, characterKey: "chaos_fox", nameFa: "روباه آشوب", roleTitleFa: "کلاهبردار", powerFa: "🦊 تله تعویض امتیاز پایان راند با هدف", passiveFa: "جلو زدن از هدف +۱۰ CP" },
  { role: 3, characterKey: "trickster_bunny", nameFa: "بانی شیاد", roleTitleFa: "قمارباز", powerFa: "🎩 شرط‌بندی روی برنده راند (+۴۰ CP)", passiveFa: "برد پیاپی +۱۰ CP اضافه" },
  { role: 4, characterKey: "cool_bear", nameFa: "خرس گنگ", roleTitleFa: "محافظ", powerFa: "🛡️ سپر دفاعی + حداقل ۴۰ CP روی خود/یار", passiveFa: "اگر یار سپردار جزو ۲ نفر اول شود +۲۰ CP" },
  { role: 5, characterKey: "wise_owl", nameFa: "جغد فیلسوف", roleTitleFa: "استراتژیست", powerFa: "🦉 دیدن و تغییر مینی‌گیم راند بعدی", passiveFa: "حضور در ۳ نفر اول راند +۱۰٪ CP" },
  { role: 6, characterKey: "masked_raccoon", nameFa: "راکون نقاب‌دار", roleTitleFa: "جیب‌بر", powerFa: "🦝 دزدی ۲۰٪ امتیاز نفر اول همین راند", passiveFa: "لو نرفتن در افشای پایانی +۲۵ CP" },
  { role: 7, characterKey: "boss_lion", nameFa: "شیر لیدر", roleTitleFa: "پادشاه", powerFa: "🦁 فرمان سلطنتی (+۲۰ CP و مصونیت)", passiveFa: "مالیات تاج +۱۰ CP در رتبه ۱ کل" },
  { role: 8, characterKey: "secret_penguin", nameFa: "پنگوئن مخفی", roleTitleFa: "مأمور دوچهره", powerFa: "🐧 عملیات مخفی: رصد نقش + ۲۵ CP", passiveFa: "سلاح کامبک ۱.۵× در راند فینال" },
  { role: 9, characterKey: "party_monkey", nameFa: "میمون پارتی", roleTitleFa: "شریک پارتی", powerFa: "🎉 لینک پارتی: میانگین امتیاز +۱۰ CP هر دو", passiveFa: "۲ راند نیمه بالا = تب هیجان +۱۵ CP" },
  { role: 10, characterKey: "drama_llama", nameFa: "لاما دراماتیک", roleTitleFa: "شایعه‌ساز", powerFa: "🔥 علامت‌گذاری هدف داغ (+پورسانت درام)", passiveFa: "بقا در حاشیه +۱۰ CP در راندهای امن" },
];
