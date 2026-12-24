import type { PipeListener, Platform } from "@/platform/platform";

declare global {
  interface Window {
    bridge?: PipeListener;
    bridgeOpen(): Promise<void>;
    bridgeWrite(message: string): Promise<void>;
  }
}

/** Takes the place of `src/platform/tauri.ts` in the browser of the tests (see `vite.config.ts`). */
export const tauriPlatform: Platform = {
  pipe: {
    open(listener) {
      window.bridge = {
        ...listener,
        opened: () => {
          console.log("bridge: opened"); // tells a test that the app is connected again
          listener.opened();
        },
      };
      void window.bridgeOpen();
    },
    write: (message) => void window.bridgeWrite(message),
  },
  preferences: {
    load: async () => JSON.parse(localStorage.getItem("preferences") ?? "null"),
    save: async (preferences) => localStorage.setItem("preferences", JSON.stringify(preferences)),
  },
};
