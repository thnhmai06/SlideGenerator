import { create } from "./en/create";
import { log } from "./en/log";
import { problems } from "./en/problems";
import { rules } from "./en/rules";

/** Every text people read, in English, which is the default. `vi.ts` has the same shape, so a missing sentence does not compile. */
export const en = {
  shell: {
    navigation: "Main sections",
    create: "New",
    progress: "Progress",
    results: "Results",
    settings: "Settings",
    about: "About",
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
  progress: { title: "Progress", subtitle: "Follow the runs under way." },
  results: { title: "Results", subtitle: "Look back at finished runs." },
};

export type Words = typeof en;
