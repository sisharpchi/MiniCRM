import { useContext } from "react";
import { Locale } from "../../lib/i18n";

const strings = {
  "AI assistance": ["Помощь ИИ", "AI yordami"],
  "Enable AI assistance": ["Включить помощь ИИ", "AI yordamini yoqish"],
  "Disable AI assistance": ["Отключить помощь ИИ", "AI yordamini o‘chirish"],
  "Enabled": ["Включена", "Yoqilgan"],
  "Disabled": ["Отключена", "O‘chirilgan"],
  "OpenAI receives selected text only when someone requests assistance. Enable this after the workspace data review.": [
    "OpenAI получает выбранный текст только по запросу. Включайте эту функцию после проверки обработки данных.",
    "OpenAI tanlangan matnni faqat yordam so‘ralganda oladi. Funksiyani ma’lumotlar ko‘rib chiqilgandan keyin yoqing.",
  ],
  "Summarize contact": ["Кратко о контакте", "Kontaktni qisqacha bayon qilish"],
  "Suggest reply": ["Предложить ответ", "Javob taklif qilish"],
  "Output language": ["Язык результата", "Natija tili"],
  "Selected recent notes and messages are sent to OpenAI.": [
    "Некоторые недавние заметки и сообщения отправляются в OpenAI.",
    "Tanlangan so‘nggi qaydlar va xabarlar OpenAI xizmatiga yuboriladi.",
  ],
  "Selected recent messages for this deal are sent to OpenAI.": [
    "Некоторые недавние сообщения по этой сделке отправляются в OpenAI.",
    "Bu bitimga tegishli tanlangan so‘nggi xabarlar OpenAI xizmatiga yuboriladi.",
  ],
  "Generate": ["Создать", "Yaratish"],
  "Review the result and verify facts before use.": [
    "Изучите результат и проверьте факты перед использованием.",
    "Ishlatishdan oldin natijani ko‘rib chiqing va faktlarni tekshiring.",
  ],
  "Summary": ["Краткое описание", "Qisqacha bayon"],
  "Suggested reply": ["Предложенный ответ", "Taklif qilingan javob"],
  "Use suggested reply": ["Использовать ответ", "Taklifni ishlatish"],
  "Replace the current reply": ["Заменить текущий ответ", "Joriy javobni almashtirish"],
  "Keep your current reply by closing this window.": [
    "Закройте окно, чтобы сохранить текущий ответ.",
    "Joriy javobni saqlash uchun oynani yoping.",
  ],
  "There is no suitable activity to summarize yet.": [
    "Подходящих записей для краткого описания пока нет.",
    "Hozircha qisqacha bayon qilish uchun mos faollik yo‘q.",
  ],
  "There are no suitable messages for a suggestion. You can type your reply.": [
    "Нет подходящих сообщений для предложения. Вы можете написать ответ.",
    "Taklif uchun mos xabarlar yo‘q. Javobni o‘zingiz yozishingiz mumkin.",
  ],
} as const;

export function useAssistanceText() {
  const { lang } = useContext(Locale);
  return (key: keyof typeof strings) => lang === "en" ? key : strings[key][lang === "ru" ? 0 : 1];
}
