import { Channel, invoke } from "@tauri-apps/api/core";
import type { Platform } from "./platform";

type PipeMessage = { type: "opened" } | { type: "received"; message: string } | { type: "closed" };

// Two invokes under way may reach Rust in either order, so each write waits for the one before.
let written: Promise<unknown> = Promise.resolve();

/** The platform of the packaged app: the Rust side holds the pipe and the preference file. */
export const tauriPlatform: Platform = {
  pipe: {
    open(listener) {
      const channel = new Channel<PipeMessage>();
      channel.onmessage = (event) => {
        if (event.type === "received") listener.received(event.message);
        else listener[event.type]();
      };
      void invoke("pipe_open", { channel });
    },
    write(message) {
      // The error is not logged: a message can hold a password.
      written = written.then(() => invoke("pipe_write", { message })).catch(() => console.error("pipe_write failed"));
    },
  },
  preferences: {
    load: () => invoke("preferences_load"),
    save: (preferences) => invoke("preferences_save", { preferences }),
  },
};
