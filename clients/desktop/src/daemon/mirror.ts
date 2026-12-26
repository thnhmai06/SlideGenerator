import { createStore } from "zustand/vanilla";
import { ConnectionLost, type DaemonClient } from "./client";
import type { DaemonInfo, Events, Name, Run, Settings, UpdateState, Workbook, Worksheet } from "./contract";

/** What the daemon says, kept up to date by its events. A part is `null` until it was read for the first time. */
export type Mirror = {
  runs: Run[] | null;
  settings: Settings | null;
  update: UpdateState | null;
  info: DaemonInfo | null;
};

/** Reads the state at every connection and applies the events that are newer than what was read. */
export function createMirror(client: DaemonClient) {
  const store = createStore<Mirror>(() => ({ runs: null, settings: null, update: null, info: null }));

  const runs = new Topic<Run[]>((value) => store.setState({ runs: value }));
  for (const type of Object.keys(RUN_CHANGES) as RunEvent[]) {
    client.on(type, (body) =>
      runs.change(body.revision, (now) => (RUN_CHANGES[type] as Change<RunEvent>)(now, body as never)),
    );
  }
  const settings = new Topic<Settings>((value) => store.setState({ settings: value }));
  client.on("settings.changed", (body) => settings.change(body.revision, () => body.settings));
  const update = new Topic<UpdateState>((value) => store.setState({ update: value }));
  client.on("update.changed", (body) => update.change(body.revision, () => body.update));

  client.onConnection((connected) => {
    if (!connected) return;
    for (const topic of [runs, settings, update]) topic.restart();
    client.send("run.list", {}).then((read) => runs.read(read.revision, read.runs), ignoreLoss);
    client.send("settings.get", {}).then((read) => settings.read(read.revision, read.settings), ignoreLoss);
    client.send("update.get", {}).then((read) => update.read(read.revision, read.update), ignoreLoss);
    client.send("daemon.getInfo", {}).then((info) => store.setState({ info }), ignoreLoss);
  });
  return store;
}

/** The next connection reads everything again. */
function ignoreLoss(error: unknown): void {
  if (!(error instanceof ConnectionLost)) throw error;
}

const BURST = 100;

/** One part of the state with its own revision. Events that come before the first read are kept for it. */
class Topic<T> {
  private value: T | null = null;
  private due: ReturnType<typeof setTimeout> | undefined;
  private kept: { revision: number; apply: (value: T) => T }[] = [];

  constructor(private readonly show: (value: T) => void) {}

  restart(): void {
    clearTimeout(this.due);
    this.due = undefined;
    this.value = null;
    this.kept = [];
  }

  read(revision: number, value: T): void {
    const newer = this.kept.filter((change) => change.revision > revision);
    this.kept = [];
    this.set(newer.reduce((now, change) => change.apply(now), value));
  }

  change(revision: number, apply: (value: T) => T): void {
    if (this.value === null) {
      this.kept.push({ revision, apply });
      return;
    }
    this.value = apply(this.value);
    // Events come in bursts, dozens a second with many worksheets at work: a burst is shown once.
    this.due ??= setTimeout(() => this.value !== null && this.set(this.value), BURST);
  }

  private set(value: T): void {
    clearTimeout(this.due);
    this.due = undefined;
    this.value = value;
    this.show(value);
  }
}

// #region Changes of the runs

type RunEvent =
  | `run.${"added" | "changed" | "deleted" | "reordered"}`
  | `run.workbook.${"changed" | "deleted"}`
  | `run.worksheet.${"changed" | "deleted" | "reordered"}`;
type Change<E extends RunEvent> = (runs: Run[], body: Events[E]) => Run[];

const RUN_CHANGES: { [E in RunEvent]: Change<E> } = {
  "run.added": (runs, { run }) => [...without(runs, run.name), run],
  "run.changed": (runs, { run }) => edit(runs, run.name, (old) => ({ ...old, ...run })),
  "run.deleted": (runs, { run }) => without(runs, run),
  "run.reordered": (runs, { runs: queue }) =>
    runs.map((run) => {
      const place = queue.indexOf(run.name);
      return place < 0 ? run : { ...run, order: place + 1 };
    }),
  "run.workbook.changed": (runs, { run, workbook }) =>
    editWorkbook(runs, run, workbook.name, (old) => ({ ...old, ...workbook })),
  "run.workbook.deleted": (runs, { run, workbook }) =>
    edit(runs, run, (old) => ({ ...old, workbooks: without(old.workbooks, workbook) })),
  "run.worksheet.changed": (runs, { run, workbook, worksheet }) =>
    editWorkbook(runs, run, workbook, (old) => ({
      ...old,
      worksheets: edit<Worksheet>(old.worksheets, worksheet.name, () => worksheet),
    })),
  "run.worksheet.deleted": (runs, { run, workbook, worksheet }) =>
    editWorkbook(runs, run, workbook, (old) => ({ ...old, worksheets: without(old.worksheets, worksheet) })),
  "run.worksheet.reordered": (runs, { run, worksheets: queue }) =>
    edit(runs, run, (old) => ({
      ...old,
      workbooks: old.workbooks.map((workbook) => ({
        ...workbook,
        worksheets: workbook.worksheets.map((sheet) => {
          const place = queue.findIndex((at) => at.workbook === workbook.name && at.worksheet === sheet.name);
          return place < 0 ? sheet : { ...sheet, order: place + 1 };
        }),
      })),
    })),
};

function edit<T extends { name: Name }>(items: T[], name: Name, change: (item: T) => T): T[] {
  return items.map((item) => (item.name === name ? change(item) : item));
}

function editWorkbook(runs: Run[], run: Name, workbook: Name, change: (item: Workbook) => Workbook): Run[] {
  return edit(runs, run, (old) => ({ ...old, workbooks: edit(old.workbooks, workbook, change) }));
}

function without<T extends { name: Name }>(items: T[], name: Name): T[] {
  return items.filter((item) => item.name !== name);
}

// #endregion
