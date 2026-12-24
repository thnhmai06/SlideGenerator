import { copyFileSync, mkdirSync, readFileSync, statSync } from "node:fs";
import { join, resolve, sep } from "node:path";
import type { Page } from "@playwright/test";

/** Does in Node what `src-tauri/src/files.rs` and the dialogs do in the app. */
export class TestFiles {
  /** The documents folder of the test, inside the folder that goes with the daemon. */
  readonly documents: string;
  /** What was opened or shown. */
  readonly opened: { how: "open" | "reveal"; path: string }[] = [];
  private readonly answers: unknown[] = [];

  constructor(
    private readonly page: Page,
    private readonly user: string,
  ) {
    this.documents = join(user, "Documents");
    mkdirSync(this.documents);
  }

  /** Answers the next dialog: paths for `pick`, a path for `pickFolder` and `savePreview`. Without one it is closed. */
  next(answer: string | string[]): void {
    this.answers.push(answer);
  }

  async over(): Promise<void> {
    await this.page.evaluate(() => window.bridgeDrop?.over());
  }

  async drop(paths: string[]): Promise<void> {
    await this.page.evaluate((paths) => window.bridgeDrop?.dropped(paths), paths);
  }

  async serve(): Promise<void> {
    await this.page.exposeFunction("bridgeFiles", (call: keyof TestFiles["calls"], ...args: never[]) =>
      (this.calls[call] as (...args: never[]) => unknown)(...args),
    );
    await this.page.route("**/__preview?*", (route) => {
      const path = new URL(route.request().url()).searchParams.get("path") ?? "";
      return this.inside("Previews", path)
        ? route.fulfill({ path, contentType: "image/png" })
        : route.fulfill({ status: 403 });
    });
  }

  private readonly calls = {
    machine: () => ({ os: "linux", documents: this.documents, tray: true }),
    pick: () => this.answers.shift() ?? [],
    pickFolder: () => this.answers.shift() ?? null,
    savePreview: (preview: string) => {
      if (!this.inside("Previews", preview)) throw new Error("not a preview");
      const target = this.answers.shift() as string | undefined;
      if (target) copyFileSync(preview, target);
      return !!target;
    },
    modified: (paths: string[]) =>
      paths.map((path) => {
        const file = statSync(path, { throwIfNoEntry: false });
        return file ? Math.floor(file.mtimeMs) : null;
      }),
    open: (path: string) => void this.opened.push({ how: "open", path }),
    reveal: (path: string) => void this.opened.push({ how: "reveal", path }),
    // The logs of a test are short: no cap.
    readLog: (path: string, from: number) => {
      if (!this.inside("Logs", path)) throw new Error("not a log");
      const file = readFileSync(path);
      const start = file.length < from ? 0 : from;
      const end = Math.max(start, file.lastIndexOf("\n") + 1);
      return { text: file.toString("utf8", start, end), end };
    },
  };

  private inside(folder: string, path: string): boolean {
    return resolve(path).startsWith(join(this.user, folder) + sep);
  }
}
