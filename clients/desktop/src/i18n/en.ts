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
};
