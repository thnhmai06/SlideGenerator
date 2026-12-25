import type { Socket } from "node:net";
import { test as base, type Page } from "@playwright/test";
import { TestDaemon } from "./daemon";
import { TestFiles } from "./files";

/** Opens the app in the browser with a real daemon behind it. `platform.ts` is the other half, inside the page. */
export const test = base.extend<{ daemon: TestDaemon; files: TestFiles; app: Page }>({
  // Playwright reads the needed fixtures from this pattern and accepts no plain parameter; the name costs nothing.
  daemon: async ({ browserName: _ }, use) => {
    const daemon = new TestDaemon();
    daemon.start();
    await use(daemon);
    await daemon.dispose();
  },
  files: async ({ page, daemon }, use) => {
    await use(new TestFiles(page, daemon.folder));
  },
  app: async ({ page, daemon, files }, use) => {
    const bridge = new Bridge(page, daemon);
    await page.exposeFunction("bridgeOpen", () => bridge.start());
    await page.exposeFunction("bridgeWrite", (message: string) => bridge.write(message));
    await page.exposeFunction("bridgeRelease", () => bridge.release());
    await files.serve();
    await page.goto("/");
    await use(page);
    bridge.close();
  },
});
export { expect } from "@playwright/test";

/** Does in Node what `src-tauri/src/pipe.rs` does in the app. */
class Bridge {
  private socket: Socket | null = null;
  private told: Promise<unknown> = Promise.resolve();
  private over = false;

  constructor(
    private readonly page: Page,
    private readonly daemon: TestDaemon,
  ) {}

  start(): void {
    this.over = false;
    this.open();
  }

  private open(): void {
    let buffer = Buffer.alloc(0);
    let connected = false;
    const socket = this.daemon.connect();
    socket.on("connect", () => {
      connected = true;
      this.socket = socket;
      this.tell("opened");
    });
    socket.on("data", (chunk: Buffer) => {
      buffer = Buffer.concat([buffer, chunk]);
      while (buffer.length >= 4 && buffer.length >= 4 + buffer.readUInt32BE()) {
        const end = 4 + buffer.readUInt32BE();
        this.tell("received", buffer.toString("utf8", 4, end));
        buffer = buffer.subarray(end);
      }
    });
    socket.on("error", () => {}); // "close" follows
    socket.on("close", () => {
      this.socket = null;
      if (connected) this.tell("closed");
      if (!this.over) setTimeout(() => this.open(), 100);
    });
  }

  write(message: string): void {
    const body = Buffer.from(message);
    const head = Buffer.alloc(4);
    head.writeUInt32BE(body.length);
    this.socket?.write(Buffer.concat([head, body]));
  }

  release(): void {
    this.over = true;
  }

  close(): void {
    this.over = true;
    this.socket?.destroy();
  }

  /** One after the other, so the page gets the messages in their order. */
  private tell(kind: "opened" | "received" | "closed", message?: string): void {
    this.told = this.told
      .then(() =>
        this.page.evaluate(([kind, message]) => window.bridge?.[kind](message ?? ""), [kind, message] as const),
      )
      .catch(() => {}); // the page is closed
  }
}
