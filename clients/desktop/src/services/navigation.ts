import { createStore } from "zustand/vanilla";
import type { Name, Run } from "@/daemon/contract";

export const TABS = ["create", "progress", "results"] as const;
export type Tab = (typeof TABS)[number];
export type DialogName = "settings" | "about";

/** What to bring into view: a run, or one of its worksheets. */
export type Target = { run: Name; workbook?: Name; worksheet?: Name };

export type Navigation = {
  /** `null` until the state of the runs is known. */
  tab: Tab | null;
  dialog: DialogName | null;
  /** Taken by the screen that shows it, which then sets it back to `null`. */
  target: Target | null;
};

/** Where the user is. A feature leads to another one through it. */
export const createNavigation = () => createStore<Navigation>(() => ({ tab: null, dialog: null, target: null }));

/** Whether a run belongs in the progress tab. The others are in the results. */
export const unfinished = (run: Run) => run.status === "Running" || run.status === "Pending" || run.status === "Paused";

/** Where the app opens: at the work that is waiting, else at a new one. */
export function startTab(runs: Run[]): Tab {
  return runs.some(unfinished) ? "progress" : "create";
}

/** What a key press asks to open. */
export function shortcut(press: Pick<KeyboardEvent, "key" | "ctrlKey" | "metaKey">): Tab | "settings" | null {
  if (!press.ctrlKey && !press.metaKey) return null;
  if (press.key === ",") return "settings";
  return TABS[Number(press.key) - 1] ?? null;
}
