import { useContext } from "react";
import { useScope } from "./api";
import { Locale } from "./i18n";

export function useWorkspaceTime() {
  const { workspace } = useScope();
  const { lang } = useContext(Locale);
  const timeZone = workspace.zone;
  const locale = { en: "en-GB", ru: "ru-RU", uz: "uz-Latn-UZ" }[lang];
  return {
    dateTime: (value: string) =>
      new Intl.DateTimeFormat(locale, { timeZone, dateStyle: "medium", timeStyle: "short" }).format(new Date(value)),
    time: (value: string) =>
      new Intl.DateTimeFormat(locale, { timeZone, timeStyle: "short" }).format(new Date(value)),
    isToday: (value: string, now: Date) => {
      const day = new Intl.DateTimeFormat(locale, { timeZone, dateStyle: "short" });
      return day.format(new Date(value)) === day.format(now);
    },
    zone: timeZone,
  };
}
