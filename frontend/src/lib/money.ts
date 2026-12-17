import { useContext } from "react";
import { Locale } from "./i18n";

export function useMoney() {
  const { lang } = useContext(Locale);
  const locale = { en: "en-GB", ru: "ru-RU", uz: "uz-Latn-UZ" }[lang];
  const wholeFormat = new Intl.NumberFormat(locale);
  const decimal = wholeFormat.formatToParts(0.1).find(({ type }) => type === "decimal")?.value ?? ".";
  return (amount: string) => {
    const [whole, fraction] = amount.split(".");
    const cents = fraction && Number(fraction) !== 0 ? decimal + fraction : "";
    return wholeFormat.format(BigInt(whole)) + cents + " UZS";
  };
}

export function cents(amount: string) {
  const [whole, fraction = ""] = amount.split(".");
  return BigInt(whole) * 100n + BigInt(fraction.padEnd(2, "0"));
}

export function decimalAmount(amount: bigint) {
  return (amount / 100n).toString() + "." + (amount % 100n).toString().padStart(2, "0");
}
