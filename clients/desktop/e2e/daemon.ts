import { type ChildProcess, spawn } from "node:child_process";
import { randomUUID } from "node:crypto";
import { once } from "node:events";
import { mkdtempSync, rmSync } from "node:fs";
import { connect, type Socket } from "node:net";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";

const EXE = process.platform === "win32" ? ".exe" : "";
const PROGRAM =
  process.env.SLIDEFILLER_DAEMON ??
  resolve(import.meta.dirname, `../../../daemon/src/SlideFiller/bin/Debug/net11.0/SlideFiller${EXE}`);

/** A real daemon on a pipe and in a folder of its own, so that tests never touch the developer's. */
export class TestDaemon {
  readonly folder = mkdtempSync(join(tmpdir(), "slidefiller-e2e-"));
  private readonly pipe = `sf-e2e-${randomUUID().slice(0, 8)}`;
  private process: ChildProcess | null = null;

  start(): void {
    const env = { ...process.env, SLIDEFILLER_USER_PATH: this.folder };
    this.process = spawn(PROGRAM, ["serve", "--pipe", this.pipe], { env, stdio: "ignore" });
  }

  /** Ends it as a crash would. */
  async kill(): Promise<void> {
    const running = this.process;
    this.process = null;
    if (!running || running.exitCode !== null) return;
    const gone = new Promise((done) => running.once("exit", done));
    running.kill("SIGKILL");
    await gone;
  }

  /** Waits until it has ended by itself, and says how. */
  async exited(): Promise<number | null> {
    const running = this.process;
    if (!running) return null;
    return running.exitCode ?? new Promise((done) => running.once("exit", done));
  }

  async dispose(): Promise<void> {
    await this.kill();
    rmSync(this.folder, { recursive: true, force: true, maxRetries: 5 });
  }

  connect(): Socket {
    const address =
      process.platform === "win32"
        ? `\\\\.\\pipe\\${this.pipe}`
        : join(process.env.TMPDIR ?? "/tmp", `CoreFxPipe_${this.pipe}`);
    return connect(address);
  }

  /** Asks as another client would, so the app only hears of it. */
  async ask(message: string, body: unknown): Promise<{ result?: unknown; error?: unknown }> {
    const socket = this.connect();
    await once(socket, "connect");
    const call = Buffer.from(JSON.stringify({ jsonrpc: "2.0", id: 1, method: "send", params: [message, body] }));
    const head = Buffer.alloc(4);
    head.writeUInt32BE(call.length);
    socket.write(Buffer.concat([head, call]));
    let buffer = Buffer.alloc(0);
    return new Promise((done, fail) => {
      socket.on("error", fail);
      socket.on("close", () => fail(new Error(`The daemon left before it answered ${message}.`)));
      socket.on("data", (chunk: Buffer) => {
        buffer = Buffer.concat([buffer, chunk]);
        while (buffer.length >= 4 && buffer.length >= 4 + buffer.readUInt32BE()) {
          const end = 4 + buffer.readUInt32BE();
          const answer = JSON.parse(buffer.toString("utf8", 4, end));
          buffer = buffer.subarray(end);
          if (answer.id !== 1) continue;
          done(answer);
          socket.destroy();
        }
      });
    });
  }
}
