import { createContext, useContext } from "react";
import { dealStrings } from "../features/deals/strings";
import { taskStrings } from "../features/tasks/strings";

export const languages = { en: "English", ru: "Русский", uz: "O‘zbekcha" };
export type Language = keyof typeof languages;
export const Locale = createContext<{
  lang: Language;
  change: (lang: Language) => void;
}>({ lang: "en", change: () => {} });
export function useText() {
  const { lang } = useContext(Locale);
  return (key: Key) =>
    lang === "en" ? key : translations[key][lang === "ru" ? 0 : 1];
}
type Key = keyof typeof translations;
const translations = {
  ...dealStrings,
  ...taskStrings,
  Contacts: ["Контакты", "Kontaktlar"],
  Name: ["Имя", "Ism"],
  Phone: ["Телефон", "Telefon"],
  "Search contacts": ["Поиск контактов", "Kontaktlarni qidirish"],
  "Name, phone or email": [
    "Имя, телефон или почта",
    "Ism, telefon yoki pochta",
  ],
  "No contacts yet": ["Пока нет контактов", "Hali kontakt yo‘q"],
  "No matches": ["Совпадений нет", "Natija yo‘q"],
  "Add contact": ["Добавить контакт", "Kontakt qo‘shish"],
  "Edit contact": ["Изменить контакт", "Kontaktni tahrirlash"],
  "Save contact": ["Сохранить контакт", "Kontaktni saqlash"],
  "Delete contact": ["Удалить контакт", "Kontaktni o‘chirish"],
  Delete: ["Удалить", "O‘chirish"],
  "Permanently delete this contact?": [
    "Удалить контакт навсегда?",
    "Kontakt butunlay o‘chirilsinmi?",
  ],
  "A contact with linked history cannot be deleted.": [
    "Нельзя удалить контакт с историей.",
    "Tarixi bor kontaktni o‘chirib bo‘lmaydi.",
  ],
  "Another contact has the same phone or email. Both records were kept.": [
    "У другого контакта такой же телефон или почта. Обе записи сохранены.",
    "Boshqa kontaktda shu telefon yoki pochta mavjud. Ikkala yozuv ham saqlandi.",
  ],
  "All contacts": ["Все контакты", "Barcha kontaktlar"],
  "Current record": ["Текущая запись", "Joriy yozuv"],
  "Internal notes": ["Внутренние заметки", "Ichki qaydlar"],
  "Internal note": ["Внутренняя заметка", "Ichki qayd"],
  "Add note": ["Добавить заметку", "Qayd qo‘shish"],
  "Only visible to your team": [
    "Видно только команде",
    "Faqat jamoangizga ko‘rinadi",
  ],
  "Former member": ["Бывший участник", "Sobiq a’zo"],
  "No notes yet": ["Пока нет заметок", "Hali qayd yo‘q"],
  Language: ["Язык", "Til"],
  "Sign in": ["Войти", "Kirish"],
  "Sign out": ["Выйти", "Chiqish"],
  "Create account": ["Создать аккаунт", "Hisob yaratish"],
  "Already registered?": ["Уже есть аккаунт?", "Hisobingiz bormi?"],
  "New here?": ["Нет аккаунта?", "Hisobingiz yo‘qmi?"],
  "Your name": ["Ваше имя", "Ismingiz"],
  Email: ["Электронная почта", "Elektron pochta"],
  Password: ["Пароль", "Parol"],
  "At least 12 characters": ["Минимум 12 символов", "Kamida 12 ta belgi"],
  "Account created. Sign in to continue.": [
    "Аккаунт создан. Войдите для продолжения.",
    "Hisob yaratildi. Davom etish uchun kiring.",
  ],
  Workspace: ["Рабочая область", "Ish maydoni"],
  "Choose a workspace": ["Выберите рабочую область", "Ish maydonini tanlang"],
  "Create or join": ["Создать или присоединиться", "Yaratish yoki qo‘shilish"],
  "Create workspace": ["Создать рабочую область", "Ish maydoni yaratish"],
  "Workspace name": ["Название рабочей области", "Ish maydoni nomi"],
  "Join workspace": ["Присоединиться", "Ish maydoniga qo‘shilish"],
  "Join code": ["Код приглашения", "Taklif kodi"],
  Preview: ["Проверить", "Tekshirish"],
  "Join as member": ["Вступить как участник", "A’zo sifatida qo‘shilish"],
  Settings: ["Настройки", "Sozlamalar"],
  Team: ["Команда", "Jamoa"],
  Member: ["Участник", "A’zo"],
  Owner: ["Владелец", "Egasi"],
  Remove: ["Исключить", "Chiqarish"],
  "Remove member?": ["Исключить участника?", "A’zo chiqarilsinmi?"],
  "Their open deals and pending tasks will be unassigned.": [
    "Активные сделки и задачи останутся без исполнителя.",
    "Ochiq bitim va vazifalari mas’ulsiz qoladi.",
  ],
  Invitations: ["Приглашения", "Takliflar"],
  "Create code": ["Создать код", "Kod yaratish"],
  "Share privately with one teammate. Codes expire in 24 hours and can be used once.":
    [
      "Передайте код лично одному коллеге. Код действует 24 часа и только один раз.",
      "Kodni bitta hamkasbingizga shaxsan yuboring. U 24 soat ichida bir marta ishlaydi.",
    ],
  "Shown once": ["Показывается один раз", "Bir marta ko‘rsatiladi"],
  Expires: ["Действует до", "Amal qilish muddati"],
  active: ["Активен", "Faol"],
  revoked: ["Отозван", "Bekor qilingan"],
  expired: ["Истёк", "Muddati tugagan"],
  used: ["Использован", "Ishlatilgan"],
  Revoke: ["Отозвать", "Bekor qilish"],
  "No invitations": ["Нет приглашений", "Takliflar yo‘q"],
  Cancel: ["Отмена", "Bekor qilish"],
  "Loading…": ["Загрузка…", "Yuklanmoqda…"],
  "Load more": ["Ещё", "Yana yuklash"],
  "Try again": ["Повторить", "Qayta urinish"],
  "Please sign in again.": ["Войдите ещё раз.", "Qayta kiring."],
  "Check your email and password.": [
    "Проверьте почту и пароль.",
    "Pochta va parolni tekshiring.",
  ],
  "You do not have access.": ["У вас нет доступа.", "Ruxsatingiz yo‘q."],
  "Check your connection and try again.": [
    "Проверьте подключение и повторите.",
    "Internetni tekshirib, qayta urining.",
  ],
  "Please check your entries.": [
    "Проверьте введённые данные.",
    "Kiritilgan ma’lumotlarni tekshiring.",
  ],
  "This record is unavailable.": ["Запись недоступна.", "Yozuv mavjud emas."],
  "This changed. Review the latest version before trying again.": [
    "Данные изменились. Проверьте новую версию и повторите.",
    "Ma’lumotlar o‘zgardi. Yangi versiyani tekshirib, qayta urining.",
  ],
  "Too many requests. Please try again later.": [
    "Слишком много запросов. Повторите позже.",
    "So‘rovlar ko‘p. Keyinroq qayta urining.",
  ],
  "Service unavailable. Please try again later.": [
    "Сервис недоступен. Попробуйте позже.",
    "Xizmat mavjud emas. Keyinroq qayta urining.",
  ],
} as const;
