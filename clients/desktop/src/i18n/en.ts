import type { Words } from "./vi";

export const en: Words = {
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
    nextTheme: (now, next) => `Theme: ${now}. Click to switch to ${next}.`,
  },
  common: { close: "Close", loading: "Loading" },
  create: { title: "New", subtitle: "Start a new batch run." },
  progress: { title: "Progress", subtitle: "Follow the runs under way." },
  results: { title: "Results", subtitle: "Look back at finished runs." },
};
