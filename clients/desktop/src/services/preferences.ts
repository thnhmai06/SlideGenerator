import { createStore, type StoreApi } from "zustand/vanilla";
import type { PreferenceFile } from "@/platform/platform";

export const LANGUAGES = ["vi", "en"] as const;
export const THEMES = ["light", "dark", "system"] as const;
export type Language = (typeof LANGUAGES)[number];
export type Theme = (typeof THEMES)[number];

/** The settings of this app on this machine. The daemon keeps its own. */
export type Preferences = { language: Language; theme: Theme; closeToTray: boolean };

/** Reads the file once and writes it at every change. `locale` is that of the system, such as `vi-VN`. */
export async function createPreferences(file: PreferenceFile, locale: string): Promise<StoreApi<Preferences>> {
  const stored = ((await file.load()) ?? {}) as Partial<Record<keyof Preferences, unknown>>;
  const store = createStore<Preferences>(() => ({
    language: known(LANGUAGES, stored.language) ?? (locale.startsWith("vi") ? "vi" : "en"),
    theme: known(THEMES, stored.theme) ?? "system",
    closeToTray: typeof stored.closeToTray === "boolean" ? stored.closeToTray : true,
  }));
  store.subscribe((preferences) => void file.save(preferences));
  return store;
}

function known<T>(values: readonly T[], value: unknown): T | undefined {
  return values.find((item) => item === value);
}
