import type { Run } from "@/daemon/contract";

export const TABS = ["create", "progress", "results"] as const;
export type Tab = (typeof TABS)[number];
export type DialogName = "settings" | "about";

/** Where the app opens: at the work that is waiting, else at a new one. */
export function startTab(runs: Run[]): Tab {
  return runs.some((run) => ["Running", "Pending", "Paused"].includes(run.status)) ? "progress" : "create";
}

/** What a key press asks to open. */
export function shortcut(press: Pick<KeyboardEvent, "key" | "ctrlKey" | "metaKey">): Tab | "settings" | null {
  if (!press.ctrlKey && !press.metaKey) return null;
  if (press.key === ",") return "settings";
  return TABS[Number(press.key) - 1] ?? null;
}
