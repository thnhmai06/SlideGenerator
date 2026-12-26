import { afterEach, beforeEach, describe, expect, test, vi } from "vitest";
import type { Run, Status, UpdateState, Worksheet } from "@/daemon/contract";
import { fakePlatform } from "@/platform/fake-platform";
import type { Machine, Notice, ShellListener, Tray } from "@/platform/platform";
import { createServices } from "@/services/services";
import { connectDesktop } from "./desktop";

const locked = { type: "Workbook.Locked", message: "m", path: "/d/Grades.xlsx" } as const;
const sheet = (name: string, status: Status, over: Partial<Worksheet> = {}): Worksheet => ({
  name,
  source: name,
  presentation: `/out/${name}.pptx`,
  status,
  order: 1,
  current: 10,
  total: 40,
  warnings: 0,
  finished: null,
  error: status === "Failed" ? locked : null,
  ...over,
});
const run = (name: string, status: Status, worksheets: Worksheet[], over: Partial<Run> = {}): Run => ({
  name,
  status,
  order: 1,
  created: "2026-12-25T08:00:00Z",
  finished: null,
  saveFolder: "/out",
  logPath: "/log",
  warnings: 0,
  workbooks: [{ name: "Grades", path: "/d/Grades.xlsx", status, warnings: 0, worksheets }],
  ...over,
});

async function setUp({ os = "linux" as Machine["os"], tray = true, closeToTray = true, runs = [] as Run[] } = {}) {
  const seen = { titles: [] as string[], progress: [] as unknown[], trays: [] as Tray[], notices: [] as Notice[] };
  const calls: string[] = [];
  let user = {} as ShellListener;
  const platform = fakePlatform({
    machine: { os, tray },
    preferences: { load: async () => ({ closeToTray }) },
    shell: {
      listen: (listener) => {
        user = listener;
      },
      setTitle: (title) => seen.titles.push(title),
      setProgress: (progress) => seen.progress.push(progress),
      setTray: (tray) => seen.trays.push(tray),
      notify: (notice) => seen.notices.push(notice),
      show: () => calls.push("show"),
      hide: () => calls.push("hide"),
      quit: async () => void calls.push("quit"),
    },
  });
  const services = await createServices(platform);
  connectDesktop(services);
  const tell = (runs: Run[]) => services.mirror.setState({ runs });
  if (runs.length) tell(runs);
  return { services, seen, calls, tell, user };
}

let focused = false;
beforeEach(() => {
  focused = false;
  const stored = new Map<string, string>();
  vi.stubGlobal("document", { hasFocus: () => focused });
  vi.stubGlobal("localStorage", {
    getItem: (key: string) => stored.get(key) ?? null,
    setItem: (key: string, value: string) => stored.set(key, value),
  });
});
afterEach(() => vi.unstubAllGlobals());

describe("title and taskbar", () => {
  test("count only what is at work or waits for its turn", async () => {
    const { seen, tell } = await setUp();
    tell([
      run("A", "Running", [sheet("1", "Running"), sheet("2", "Cancelled")]),
      run("B", "Pending", [sheet("1", "Pending", { current: 0, total: 60 })]),
      run("C", "Paused", [sheet("1", "Paused")]),
    ]);
    expect(seen.titles.at(-1)).toBe("10/100 (10%) - SlideFiller");
    expect(seen.progress.at(-1)).toEqual({ part: 0.1 });

    tell([run("A", "Running", [sheet("1", "Running", { total: null })])]);
    expect(seen.titles.at(-1)).toBe("10 slides… - SlideFiller");
    expect(seen.progress.at(-1)).toEqual({ part: null });

    tell([run("A", "Paused", [sheet("1", "Paused")])]);
    expect(seen.titles.at(-1)).toBe("SlideFiller");
    expect(seen.progress.at(-1)).toBeNull();
  });

  test("are told only when they change", async () => {
    const { seen, tell } = await setUp();
    const before = seen.titles.length;
    tell([run("A", "Running", [sheet("1", "Running")])]);
    tell([run("A", "Running", [sheet("1", "Running", { warnings: 1 })])]);
    expect(seen.titles.length).toBe(before + 1);
  });
});

describe("closing", () => {
  test("hides the window and says once where it went", async () => {
    const { user, calls, seen } = await setUp();
    expect(seen.trays.at(-1)?.groups.at(-2)).toEqual([{ id: "hide", label: "Hide window" }]);
    user.closing();
    expect(calls).toEqual(["hide"]);
    expect(seen.notices.map(({ id }) => id)).toEqual(["tray"]);
    expect(seen.trays.at(-1)?.groups.at(-2)).toEqual([{ id: "show", label: "Show window" }]);

    user.chosen("show");
    user.closing();
    expect(calls).toEqual(["hide", "show", "hide"]);
    expect(seen.notices).toHaveLength(1);
  });

  test.each([
    { tray: false, closeToTray: true },
    { tray: true, closeToTray: false },
  ])("quits when it cannot or may not hide, also with runs at work: %o", async (setup) => {
    const { user, calls } = await setUp({ ...setup, runs: [run("A", "Running", [sheet("1", "Running")])] });
    user.closing();
    await vi.waitFor(() => expect(calls).toEqual(["hide", "quit"]));
  });

  test("hides into the Dock of macOS, which has no tray icon", async () => {
    const { user, calls, seen } = await setUp({ os: "macos" });
    user.closing();
    expect(calls).toEqual(["hide"]);
    expect(seen.trays).toEqual([]);
    expect(seen.notices.map(({ body }) => body)).toEqual([
      "Find it in the Dock. Your runs continue in the background.",
    ]);
  });
});

test("a tray that comes after the start is used from then on", async () => {
  const { user, calls, seen } = await setUp({ tray: false });
  expect(seen.trays).toEqual([]);

  user.trayCame();
  expect(seen.trays).toHaveLength(1);

  user.closing();
  expect(calls).toEqual(["hide"]);
});

test("the tray opens the tabs and the dialogs and speaks the chosen language", async () => {
  const { user, services, calls, seen } = await setUp();
  user.chosen("results");
  expect(services.navigation.getState()).toMatchObject({ tab: "results", dialog: null });
  user.chosen("about");
  expect(services.navigation.getState()).toMatchObject({ tab: "results", dialog: "about" });
  expect(calls).toEqual(["show", "show"]);

  services.preferences.setState({ language: "vi" });
  expect(seen.trays.at(-1)?.groups.at(-1)).toEqual([{ id: "quit", label: "Thoát" }]);
});

describe("notifications", () => {
  const start = [run("A", "Running", [sheet("1", "Running"), sheet("2", "Running"), sheet("3", "Running")])];

  test("tell the first failure of a run and then how it ended", async () => {
    const { seen, tell } = await setUp({ runs: start });
    tell([run("A", "Running", [sheet("1", "Failed"), sheet("2", "Running"), sheet("3", "Running")])]);
    expect(seen.notices).toHaveLength(1);
    expect(seen.notices[0].title).toBe("1 stopped");
    expect(JSON.parse(seen.notices[0].id)).toEqual({ run: "A", workbook: "Grades", worksheet: "1" });

    tell([run("A", "Running", [sheet("1", "Failed"), sheet("2", "Failed"), sheet("3", "Running")])]);
    expect(seen.notices).toHaveLength(1);

    const last = sheet("3", "Complete", { current: 40 });
    tell([run("A", "Failed", [sheet("1", "Failed"), sheet("2", "Failed"), last], { warnings: 1 })]);
    expect(seen.notices).toHaveLength(2);
    expect(seen.notices[1].title).toBe("A ended with errors");
    expect(seen.notices[1].body).toBe("60 slides in 3 presentations. 2 worksheets failed. 1 warning to review.");
  });

  test("a failure that ends the run is told once", async () => {
    const { seen, tell } = await setUp({ runs: [run("A", "Running", [sheet("1", "Running")])] });
    tell([run("A", "Failed", [sheet("1", "Failed")])]);
    expect(seen.notices.map(({ title }) => title)).toEqual(["A ended with errors"]);
  });

  test("say nothing of what the user did or already sees, nor of what was there at the start", async () => {
    const { seen, tell } = await setUp({ runs: [run("A", "Running", [sheet("1", "Failed"), sheet("2", "Running")])] });
    tell([run("A", "Paused", [sheet("1", "Failed"), sheet("2", "Paused")])]);
    tell([run("A", "Cancelled", [sheet("1", "Cancelled"), sheet("2", "Cancelled")])]);
    focused = true;
    tell([run("B", "Running", [sheet("1", "Running"), sheet("2", "Running")])]);
    tell([run("B", "Running", [sheet("1", "Failed"), sheet("2", "Running")])]);
    focused = false;
    tell([run("B", "Running", [sheet("1", "Failed"), sheet("2", "Failed"), sheet("3", "Running")])]);
    expect(seen.notices).toEqual([]);
  });

  test("count anew for a run that is resumed after it ended", async () => {
    const { seen, tell } = await setUp({ runs: start });
    tell([run("A", "Failed", [sheet("1", "Failed")])]);
    tell([run("A", "Running", [sheet("1", "Pending"), sheet("2", "Running")])]);
    tell([run("A", "Running", [sheet("1", "Failed"), sheet("2", "Running")])]);
    expect(seen.notices).toHaveLength(2);
  });

  test("open what they are about", async () => {
    const { user, services, calls } = await setUp();
    user.opened(JSON.stringify({ run: "A" }));
    expect(services.navigation.getState()).toMatchObject({ target: { run: "A" }, dialog: null });
    user.opened("update");
    expect(services.navigation.getState().dialog).toBe("about");
    expect(calls).toEqual(["show", "show"]);
  });

  test("tell of an update once per version, when the user has something to do", async () => {
    const { seen, services } = await setUp();
    const update = (status: UpdateState["status"], version: string) =>
      services.mirror.setState({ update: { status, release: { version } } as UpdateState });
    services.mirror.setState({ settings: { update: { autoUpdate: true } } as never });
    update("Available", "2.1.0");
    expect(seen.notices).toEqual([]);
    update("RestartRequired", "2.1.0");
    update("Checking", "2.1.0");
    update("RestartRequired", "2.1.0");
    expect(seen.notices.map(({ title }) => title)).toEqual(["SlideFiller 2.1.0 is ready"]);

    services.mirror.setState({ settings: { update: { autoUpdate: false } } as never });
    update("Available", "2.2.0");
    expect(seen.notices.at(-1)?.title).toBe("SlideFiller 2.2.0 is available");
  });
});
