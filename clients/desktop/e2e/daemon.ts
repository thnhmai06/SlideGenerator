import { type ChildProcess, spawn } from "node:child_process";
import { randomUUID } from "node:crypto";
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
}
