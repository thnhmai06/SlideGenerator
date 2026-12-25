import { createStore, type StoreApi } from "zustand/vanilla";
import type { DaemonClient } from "@/daemon/client";
import type { Platform } from "@/platform/platform";

/** How long a daemon that does not answer can hold the app back. */
const PATIENCE = 5000;

export type Leave = {
  /** Opens the app again, with the update that was downloaded. */
  restart: boolean;
};

export type Leaving = {
  /** The way out that is under way, `null` while the app stays. */
  store: StoreApi<Leave | null>;
  /** Every way out goes through here. Asks nothing: the runs are paused and can go on the next time. */
  leave(restart?: boolean): Promise<void>;
};

/** The way out of the app: it stops the daemon, which pauses the runs, and then quits. */
export function createLeaving(client: DaemonClient, { pipe, shell }: Platform): Leaving {
  const store = createStore<Leave | null>(() => null);
  return {
    store,
    async leave(restart = false) {
      if (store.getState()) return;
      store.setState({ restart }, true);
      if (!restart) shell.hide();
      await pipe.release().catch(() => {});
      // A lost connection counts as success, and a daemon that is not there needs no stop.
      const stopped = client.send("daemon.shutdown", {}).catch(() => {});
      await Promise.race([stopped, new Promise((resolve) => setTimeout(resolve, PATIENCE))]);
      await shell.quit(restart);
    },
  };
}
