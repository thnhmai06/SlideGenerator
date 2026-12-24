import { useStore } from "zustand";
import { createStore } from "zustand/vanilla";
import { ConnectionLost } from "@/daemon/client";
import type { Name, Run, WorksheetRef } from "@/daemon/contract";
import type { Target } from "@/services/navigation";
import { type Services, useServices } from "@/services/services";
import { createRunLogs, type RunLogs } from "./run-log";
import { canPause, canStop, type Find, hasEnded, keyOf, NO_FIND, refOf, type Sheet, sheetsOf } from "./runs";

export type RunTab = "progress" | "results";

/** What this window remembers about the two run tabs. */
export type RunsView = {
  /**
   * What is open: one run in each tab, one workbook in a run, one worksheet in a workbook, one row in a worksheet. The key
   * is what holds it, see `openKey`.
   */
  open: Record<string, string | number | null>;
  /** The logs that show all their lines, by the key of what they belong to. */
  fullLogs: ReadonlySet<string>;
  find: Record<RunTab, Find>;
  /** The runs shown whole though only a part of them matches. */
  whole: ReadonlySet<Name>;
  /** The keys of the ticked worksheets while a tab is choosing. */
  chosen: Record<RunTab, ReadonlySet<string> | null>;
  /** The command under way for a worksheet and the status it had: its button is off until the daemon says it moved on. */
  sent: Record<string, Sent>;
  /** The runs that were just made or have just ended and were not opened since. */
  fresh: ReadonlySet<Name>;
  /** The runs that ended while they were in use in Progress. They stay there until they are not. */
  held: ReadonlySet<Name>;
  /** The run to bring into view. */
  highlight: Name | null;
  /** The row of a worksheet to bring into view. `turn` tells one wish from the next for the same row. */
  row: { sheet: string; row: number; turn: number } | null;
  /** The line of a log to bring into view. */
  line: { log: string; number: number; turn: number } | null;
};
type Sent = { command: Command; status: Sheet["status"] };
type Command = "pause" | "stop" | "delete";

export const openKey = {
  run: (tab: RunTab) => tab,
  workbook: (run: Name) => `run\n${run}`,
  worksheet: (run: Name, workbook: Name) => `workbook\n${run}\n${workbook}`,
  row: (sheet: string) => `worksheet\n${sheet}`,
};

const HIGHLIGHT = 4500;
const NOBODY: ReadonlySet<never> = new Set<never>();

export type RunsStore = ReturnType<typeof createRunsView>;

export function createRunsView({ client, mirror, navigation, files }: Services) {
  const logs: RunLogs = createRunLogs(client, mirror, files);
  const store = createStore<RunsView>(() => ({
    open: {},
    fullLogs: NOBODY,
    find: { progress: NO_FIND, results: NO_FIND },
    whole: NOBODY,
    chosen: { progress: null, results: null },
    sent: {},
    fresh: NOBODY,
    held: NOBODY,
    highlight: null,
    row: null,
    line: null,
  }));
  const get = store.getState;
  const set = store.setState;

  // #region Following the daemon

  const inUse = (run: Name) => {
    const { open, chosen } = get();
    const ticked = [...(chosen.progress ?? [])].some((key) => key.startsWith(`${run}\n`));
    return navigation.getState().tab === "progress" && (open.progress === run || ticked);
  };
  /** The runs that ended in Progress go to Results once nobody looks at them there. */
  const release = () => {
    const { held } = get();
    const kept = [...held].filter(inUse);
    if (kept.length < held.size) set({ held: new Set(kept) });
  };
  store.subscribe((now, before) => {
    if (now.open !== before.open || now.chosen !== before.chosen) release();
  });
  navigation.subscribe(release);

  mirror.subscribe(({ runs }, { runs: before }) => {
    if (!runs || !before || runs === before) return;
    const old = new Map(before.map((run) => [run.name, run]));
    const changes: Partial<RunsView> = {};
    const add = (field: "fresh" | "held", run: Name) => {
      changes[field] = new Set([...(changes[field] ?? get()[field]), run]);
    };
    const drop = (field: "fresh" | "held", run: Name) => {
      changes[field] = new Set([...(changes[field] ?? get()[field])].filter((name) => name !== run));
    };
    for (const run of runs) {
      const was = old.get(run.name);
      if (was === run || !was) continue;
      if (!hasEnded(was) && hasEnded(run)) {
        add("fresh", run.name);
        if (inUse(run.name)) add("held", run.name);
      } else if (hasEnded(was) && !hasEnded(run)) drop("held", run.name);
    }
    const gone = settled(get().sent, runs);
    if (gone.length) changes.sent = without(get().sent, gone);
    if (Object.keys(changes).length) set(changes);
  });

  // #endregion

  // #region Commands

  const mark = (keys: string[], sent: (key: string) => Sent) =>
    set((now) => ({ sent: { ...now.sent, ...Object.fromEntries(keys.map((key) => [key, sent(key)])) } }));
  const unmark = (keys: string[]) => set((now) => ({ sent: without(now.sent, keys) }));

  /** Sends a command for some worksheets. What was refused is available again. */
  async function command(name: "pause" | "resume" | "stop" | "delete", sheets: Sheet[]): Promise<void> {
    if (!sheets.length) return;
    if (name !== "resume") {
      const status = new Map(sheets.map((sheet) => [sheet.key, sheet.status]));
      mark([...status.keys()], (key) => ({ command: name, status: status.get(key) as Sheet["status"] }));
    }
    const keys = sheets.map((sheet) => sheet.key);
    try {
      const outcomes = await client.send(`run.worksheet.${name}`, { worksheets: sheets.map(refOf) });
      unmark(outcomes.filter((item) => item.outcome !== "Accepted").map(keyOf));
    } catch (error) {
      unmark(keys);
      if (!(error instanceof ConnectionLost)) throw error;
    }
  }

  /** Deletes worksheets. A run that loses all of them is deleted as a whole, which also stops it when it went on meanwhile. */
  async function remove(runs: Run[], sheets: Sheet[]): Promise<void> {
    const keys = new Set(sheets.map((sheet) => sheet.key));
    const whole = runs.filter((run) => sheetsOf(run).every((sheet) => keys.has(sheet.key))).map((run) => run.name);
    const rest = sheets.filter((sheet) => !whole.includes(sheet.run));
    const ofWhole = sheets.filter((sheet) => whole.includes(sheet.run));
    mark(
      ofWhole.map((sheet) => sheet.key),
      () => ({ command: "delete", status: "Complete" }),
    );
    choose("results", null);
    const deleting = async () => {
      if (!whole.length) return;
      const back = (runs: Name[]) =>
        unmark(ofWhole.filter((sheet) => runs.includes(sheet.run)).map((sheet) => sheet.key));
      try {
        const outcomes = await client.send("run.delete", { runs: whole });
        back(outcomes.filter((item) => item.outcome !== "Accepted").map((item) => item.run));
      } catch (error) {
        back(whole);
        if (!(error instanceof ConnectionLost)) throw error;
      }
    };
    await Promise.all([deleting(), command("delete", rest)]);
  }

  /** Resumes failed worksheets of Results: their runs go back to Progress, and the window goes there with them. */
  function retry(sheets: Sheet[]): void {
    void command("resume", sheets);
    set((now) => ({ chosen: { progress: null, results: null }, open: { ...now.open, progress: null } }));
    navigation.setState({ tab: "progress", target: null });
    // Not left to `target`: until the daemon answers, the run still counts as one of Results.
    show("progress", { run: sheets[0].run });
  }

  const tell = (sending: Promise<unknown>) =>
    void sending.catch((error) => {
      if (!(error instanceof ConnectionLost)) throw error;
    });

  // #endregion

  // #region Looking

  const openIn = (key: string, item: string | number | null) => set((now) => ({ open: { ...now.open, [key]: item } }));
  function toggleRun(tab: RunTab, run: Name): void {
    const shut = get().open[tab] === run;
    openIn(tab, shut ? null : run);
    if (!shut && get().fresh.has(run))
      set(({ fresh }) => ({ fresh: new Set([...fresh].filter((name) => name !== run)) }));
  }
  const choose = (tab: RunTab, keys: ReadonlySet<string> | null) =>
    set((now) => ({ chosen: { ...now.chosen, [tab]: keys } }));
  const findIn = (tab: RunTab, find: Partial<Find>) =>
    set((now) => ({ find: { ...now.find, [tab]: { ...now.find[tab], ...find } }, whole: NOBODY }));

  let turn = 0;
  const goToRow = (sheet: string, row: number) => {
    openIn(openKey.row(sheet), row);
    set({ row: { sheet, row, turn: ++turn } });
  };
  const goToLine = (log: string, number: number) =>
    set((now) => ({ fullLogs: new Set([...now.fullLogs, log]), line: { log, number, turn: ++turn } }));

  /** Opens a run and what holds the worksheet, clearing a search that hides them. */
  function show(tab: RunTab, { run, workbook, worksheet }: Target): void {
    findIn(tab, NO_FIND);
    set((now) => ({
      highlight: run,
      open: {
        ...now.open,
        ...(workbook ? { [tab]: run, [openKey.workbook(run)]: workbook } : {}),
        ...(workbook && worksheet ? { [openKey.worksheet(run, workbook)]: worksheet } : {}),
      },
    }));
    setTimeout(() => get().highlight === run && set({ highlight: null }), HIGHLIGHT);
  }

  // A run made in New can be on its way here: it is shown once it is in the list.
  const take = () => {
    const { target } = navigation.getState();
    const run = target && mirror.getState().runs?.find(({ name }) => name === target.run);
    if (!target || !run) return;
    const tab = hasEnded(run) && !get().held.has(run.name) ? "results" : "progress";
    navigation.setState({ tab, target: null });
    if (!hasEnded(run)) set(({ fresh }) => ({ fresh: new Set([...fresh, run.name]) }));
    show(tab, target);
  };
  navigation.subscribe(take);
  mirror.subscribe(take);

  // #endregion

  return {
    store,
    logs,
    pause: (sheets: Sheet[]) => command("pause", sheets.filter(canPause)),
    resume: (sheets: Sheet[]) => command("resume", sheets),
    stop: (sheets: Sheet[]) => command("stop", sheets.filter(canStop)),
    remove,
    retry,
    moveRuns: (runs: Name[], before: Name | null) => tell(client.send("run.reorder", { runs, before })),
    moveSheets: (run: Name, move: { worksheets: Place[]; before: Place | null }) =>
      tell(client.send("run.worksheet.reorder", { run, ...move })),
    openIn,
    toggleRun,
    choose,
    find: findIn,
    showWhole: (run: Name) => set((now) => ({ whole: new Set([...now.whole, run]) })),
    toggleLog: (log: string) =>
      set((now) => {
        const next = new Set(now.fullLogs);
        if (!next.delete(log)) next.add(log);
        return { fullLogs: next, line: null };
      }),
    goToRow,
    goToLine,
  };
}
type Place = Omit<WorksheetRef, "run">;

/** The keys of the commands that are over: the worksheet moved on or is gone. */
function settled(sent: RunsView["sent"], runs: Run[]): string[] {
  const keys = Object.keys(sent);
  if (!keys.length) return keys;
  const status = new Map(runs.flatMap(sheetsOf).map((sheet) => [sheet.key, sheet.status]));
  return keys.filter((key) => {
    const now = status.get(key);
    return !now || (sent[key].command !== "delete" && sent[key].status !== now);
  });
}

function without<T>(items: Record<string, T>, keys: string[]): Record<string, T> {
  const gone = new Set(keys);
  return Object.fromEntries(Object.entries(items).filter(([key]) => !gone.has(key)));
}

/** The command that everything under a row waits for, or `null`. */
export function underWay(sent: RunsView["sent"], sheets: Sheet[]): Command | null {
  const all = (command: Command, of: Sheet[]) =>
    of.length > 0 && of.every((sheet) => sent[sheet.key]?.command === command);
  if (all("delete", sheets)) return "delete";
  if (all("stop", sheets.filter(canStop))) return "stop";
  return all("pause", sheets.filter(canPause)) ? "pause" : null;
}

const views = new WeakMap<Services, RunsStore>();
/** The view lives as long as the app: a run that ends while another tab is shown is news there. */
export function useRunsView(): RunsStore {
  const services = useServices();
  let view = views.get(services);
  if (!view) {
    view = createRunsView(services);
    views.set(services, view);
  }
  return view;
}
/** A part of what the window remembers. The component draws again when that part changes. */
export function useRuns<T>(select: (view: RunsView) => T): T {
  return useStore(useRunsView().store, select);
}
