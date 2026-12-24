import { createStore, type StoreApi } from "zustand/vanilla";
import type { DaemonClient } from "@/daemon/client";
import type { Mirror } from "@/daemon/mirror";
import type { Platform } from "@/platform/platform";

/** How long a daemon that does not answer can hold the app back. */
const PATIENCE = 5000;

export type Leave = {
  /** Opens the app again, with the update that was downloaded. */
  restart: boolean;
  /** How many runs are at work and will be paused. */
  runs: number;
  /** It was agreed to, and the daemon is stopping. */
  going: boolean;
};

export type Leaving = {
  /** What is asked or under way, `null` while nobody wants to leave. */
  store: StoreApi<Leave | null>;
  /** Every way out goes through here. Asks first when runs are at work. */
  ask(restart?: boolean): void;
  confirm(): void;
  cancel(): void;
};

/** The way out of the app: it stops the daemon, which pauses the runs, and then quits. */
export function createLeaving(client: DaemonClient, mirror: StoreApi<Mirror>, { pipe, shell }: Platform): Leaving {
  const store = createStore<Leave | null>(() => null);

  const go = async (leave: Leave) => {
    store.setState({ ...leave, going: true }, true);
    if (!leave.restart) shell.hide();
    await pipe.release().catch(() => {});
    // A lost connection counts as success, and a daemon that is not there needs no stop.
    const stopped = client.send("daemon.shutdown", {}).catch(() => {});
    await Promise.race([stopped, new Promise((resolve) => setTimeout(resolve, PATIENCE))]);
    await shell.quit(leave.restart);
  };

  return {
    store,
    ask(restart = false) {
      const now = store.getState();
      if (now?.going) return;
      const runs = (mirror.getState().runs ?? []).filter(({ status }) => status === "Running" || status === "Pending");
      const leave = { restart, runs: runs.length, going: false };
      if (!leave.runs) return void go(leave);
      store.setState(leave, true);
      shell.show();
    },
    confirm() {
      const now = store.getState();
      if (now && !now.going) void go(now);
    },
    cancel() {
      if (!store.getState()?.going) store.setState(null, true);
    },
  };
}
