import { useContext } from "react";
import { Locale } from "../../lib/i18n";

const strings = {
  "Telegram connection": ["Подключение Telegram", "Telegram ulanishi"],
  "Use a dedicated bot for private text inquiries.": [
    "Используйте отдельного бота для личных текстовых обращений.",
    "Shaxsiy matnli murojaatlar uchun alohida bot ishlating.",
  ],
  "Bot token": ["Токен бота", "Bot tokeni"],
  "Connect bot": ["Подключить бота", "Botni ulash"],
  "Disconnect bot": ["Отключить бота", "Botni uzish"],
  "Disconnect this bot?": ["Отключить этого бота?", "Bot uzilsinmi?"],
  "Conversation history will be kept.": [
    "История переписки сохранится.", "Suhbat tarixi saqlanadi.",
  ],
  disconnected: ["Отключён", "Uzilgan"],
  connecting: ["Подключается", "Ulanmoqda"],
  active: ["Подключён", "Ulangan"],
  disconnecting: ["Отключается", "Uzilmoqda"],
  "connection failed": ["Ошибка подключения", "Ulanishda xato"],
  "The bot is already connected elsewhere.": [
    "Бот уже подключён в другом месте.", "Bot boshqa joyga ulangan.",
  ],
  "Use the same bot to keep this workspace’s chat history linked.": [
    "Подключите того же бота, чтобы сохранить привязку истории.",
    "Suhbat tarixi bog‘lanishini saqlash uchun o‘sha botni ulang.",
  ],
  "Telegram conversation": ["Переписка в Telegram", "Telegram suhbati"],
  "No messages yet": ["Сообщений пока нет", "Hali xabar yo‘q"],
  "Customer message": ["Сообщение клиента", "Mijoz xabari"],
  "Reply text": ["Текст ответа", "Javob matni"],
  "Reply sending is unavailable for this deal.": [
    "Отправка ответа для этой сделки недоступна.",
    "Bu bitim uchun javob yuborish imkoni yo‘q.",
  ],
  "Review reply": ["Проверить ответ", "Javobni ko‘rib chiqish"],
  "Confirm and send": ["Подтвердить и отправить", "Tasdiqlash va yuborish"],
  Recipient: ["Получатель", "Qabul qiluvchi"],
  Bot: ["Бот", "Bot"],
  "Review expired. Review the text again before sending.": [
    "Время проверки истекло. Проверьте текст снова перед отправкой.",
    "Ko‘rib chiqish muddati tugadi. Yuborishdan oldin matnni qayta tekshiring.",
  ],
  "Sending to Telegram": ["Отправляется в Telegram", "Telegramga yuborilmoqda"],
  "Accepted by Telegram": ["Принято Telegram", "Telegram qabul qildi"],
  "Telegram rejected the reply": ["Telegram отклонил ответ", "Telegram javobni rad etdi"],
  "Delivery unknown": ["Доставка неизвестна", "Yetkazilganligi noma’lum"],
  "The customer may have received this reply. Check before sending another.": [
    "Клиент мог получить ответ. Проверьте перед новой отправкой.",
    "Mijoz bu javobni olgan bo‘lishi mumkin. Yangisini yuborishdan oldin tekshiring.",
  ],
  "Acknowledge unknown delivery": [
    "Подтвердить неопределённую доставку", "Yetkazilganligi noma’lumligini tasdiqlash",
  ],
  "I understand": ["Мне понятно", "Tushundim"],
  "Unknown delivery acknowledged": [
    "Неопределённая доставка подтверждена", "Yetkazilganligi noma’lumligi tasdiqlandi",
  ],
  "Check delivery status": ["Проверить доставку", "Yetkazilish holatini tekshirish"],
  "The send response was interrupted. Check status before sending again.": [
    "Ответ об отправке прервался. Проверьте статус перед повторной отправкой.",
    "Yuborish javobi uzildi. Yana yuborishdan oldin holatni tekshiring.",
  ],
} as const;

export function useTelegramText() {
  const { lang } = useContext(Locale);
  return (key: keyof typeof strings) => lang === "en" ? key : strings[key][lang === "ru" ? 0 : 1];
}
