import type { Pipe } from "@/platform/platform";
import type { Events, Problem, Replies, Requests } from "./contract";

/** The daemon refused a request. */
export class ProblemError extends Error {
  constructor(readonly problem: Problem) {
    super(problem.message);
  }
}

/** The connection broke before the answer came. Whether the daemon did the work is unknown, so never repeat it blindly. */
export class ConnectionLost extends Error {}

type Waiting = { resolve(result: unknown): void; reject(error: Error): void };
type Answer = { id: number; result?: unknown; error?: { message: string; data?: Problem } };
type Notification = { method: "event"; params: [string, unknown] };

/** Typed requests and events over the pipe. */
export class DaemonClient {
  private readonly waiting = new Map<number, Waiting>();
  private readonly listeners = new Map<string, Set<(body: never) => void>>();
  private readonly watchers = new Set<(connected: boolean) => void>();
  private lastId = 0;
  private connected = false;

  constructor(private readonly pipe: Pipe) {
    pipe.open({
      opened: () => this.turn(true),
      received: (message) => this.receive(JSON.parse(message)),
      closed: () => this.turn(false),
    });
  }

  send<M extends keyof Requests>(message: M, body: Requests[M]): Promise<Replies[M]> {
    if (!this.connected) return Promise.reject(new ConnectionLost());
    const id = ++this.lastId;
    return new Promise((resolve, reject) => {
      this.waiting.set(id, { resolve: resolve as Waiting["resolve"], reject });
      this.pipe.write(JSON.stringify({ jsonrpc: "2.0", id, method: "send", params: [message, body] }));
    });
  }

  /** Calls `listener` for every event of a type. Returns what stops it. */
  on<E extends keyof Events>(type: E, listener: (body: Events[E]) => void): () => void {
    const listeners = this.listeners.get(type) ?? new Set();
    this.listeners.set(type, listeners.add(listener));
    return () => listeners.delete(listener);
  }

  /** Calls `watcher` each time the connection is made or lost. */
  onConnection(watcher: (connected: boolean) => void): () => void {
    this.watchers.add(watcher);
    return () => this.watchers.delete(watcher);
  }

  private turn(connected: boolean): void {
    this.connected = connected;
    for (const { reject } of this.waiting.values()) reject(new ConnectionLost());
    this.waiting.clear();
    for (const watcher of this.watchers) watcher(connected);
  }

  private receive(message: Answer | Notification): void {
    if ("method" in message) {
      const [type, body] = message.params;
      for (const listener of this.listeners.get(type) ?? []) listener(body as never);
      return;
    }
    const waiting = this.waiting.get(message.id);
    this.waiting.delete(message.id);
    if (!message.error) waiting?.resolve(message.result);
    else waiting?.reject(message.error.data ? new ProblemError(message.error.data) : new Error(message.error.message));
  }
}
