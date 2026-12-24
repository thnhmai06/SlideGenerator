/** What the app needs from the program around it. Tauri, the test bridge and the stories each implement it. */
export interface Platform {
  readonly pipe: Pipe;
  readonly preferences: PreferenceFile;
}

/** The connection to the daemon. The platform starts the daemon, connects, and connects again after a loss. */
export interface Pipe {
  /** Starts connecting. Only one listener is served: a second call takes over from the first. */
  open(listener: PipeListener): void;
  /** Sends one JSON-RPC message. Without a connection it is dropped. */
  write(message: string): void;
}

export interface PipeListener {
  opened(): void;
  received(message: string): void;
  closed(): void;
}

/** The file of the settings that belong to this app and not to the daemon. */
export interface PreferenceFile {
  /** The parsed file, or `null` when there is none or it cannot be read. */
  load(): Promise<unknown>;
  save(preferences: object): Promise<void>;
}
