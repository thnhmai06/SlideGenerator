import { about } from "./en/about";
import { create } from "./en/create";
import { desktop } from "./en/desktop";
import { log } from "./en/log";
import { problems } from "./en/problems";
import { rules } from "./en/rules";
import { runs } from "./en/runs";
import { settings } from "./en/settings";

/** Every text people read, in English, which is the default. `vi.ts` has the same shape, so a missing sentence does not compile. */
export const en = {
  shell: {
    navigation: "Main sections",
    create: "New",
    progress: "Progress",
    results: "Results",
    settings: "Settings",
    about: "About",
    docs: "User guide",
    freshResults: "New results",
    updateWaiting: "Update available",
    theme: { light: "Light", dark: "Dark", system: "System" },
    nextTheme: (now: string, next: string) => `Theme: ${now}. Click to switch to ${next}.`,
  },
  common: { close: "Close", cancel: "Cancel", loading: "Loading", clearSearch: "Clear the search" },
  create,
  rules,
  log,
  problems,
  runs,
  settings,
  about,
  desktop,
};

export type Words = typeof en;
