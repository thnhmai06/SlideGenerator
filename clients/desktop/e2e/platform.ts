import type { DropListener, PipeListener, Platform } from "@/platform/platform";

declare global {
  interface Window {
    bridge?: PipeListener;
    bridgeDrop?: DropListener;
    testPlatform: Platform;
    bridgeFiles<T>(call: string, ...args: unknown[]): Promise<T>;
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
  files: {
    pick: (ask) => window.bridgeFiles("pick", ask),
    pickFolder: (ask) => window.bridgeFiles("pickFolder", ask),
    savePreview: (preview, name) => window.bridgeFiles("savePreview", preview, name),
    modified: (paths) => window.bridgeFiles("modified", paths),
    open: (path) => window.bridgeFiles("open", path),
    reveal: (path) => window.bridgeFiles("reveal", path),
    previewUrl: (path) => `/__preview?path=${encodeURIComponent(path)}`,
    readLog: (path, from) => window.bridgeFiles("readLog", path, from),
    onDrop(listener) {
      window.bridgeDrop = listener;
      return () => {
        window.bridgeDrop = undefined;
      };
    },
  },
  machine: () => window.bridgeFiles("machine"),
};
// For the tests of the bridge itself.
window.testPlatform = tauriPlatform;
