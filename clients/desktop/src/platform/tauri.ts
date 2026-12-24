import { Channel, convertFileSrc, invoke } from "@tauri-apps/api/core";
import { getCurrentWebview } from "@tauri-apps/api/webview";
import type { Platform } from "./platform";

type PipeMessage = { type: "opened" } | { type: "received"; message: string } | { type: "closed" };

// Two invokes under way may reach Rust in either order, so each write waits for the one before.
let written: Promise<unknown> = Promise.resolve();

/** The platform of the packaged app: the Rust side holds the pipe and reaches the files. */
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
  files: {
    pick: ({ many = false, ...ask }) => invoke("pick_files", { ...ask, many }),
    pickFolder: (ask) => invoke("pick_folder", ask),
    savePreview: (preview, name) => invoke("save_preview", { preview, name }),
    modified: (paths) => invoke("files_modified", { paths }),
    open: (path) => invoke("open_file", { path }),
    reveal: (path) => invoke("reveal", { path }),
    previewUrl: (path) => convertFileSrc(path),
    readLog: (path, from) => invoke("log_read", { path, from }),
    onDrop(listener) {
      const stop = getCurrentWebview().onDragDropEvent(({ payload }) => {
        // A drag without files, such as of a piece of text, is not one to tell of.
        if (payload.type === "enter" && payload.paths.length) listener.over();
        else if (payload.type === "drop" && payload.paths.length) listener.dropped(payload.paths);
        else if (payload.type === "drop" || payload.type === "leave") listener.left();
      });
      return () => void stop.then((unlisten) => unlisten());
    },
  },
  machine: () => invoke("machine"),
};
