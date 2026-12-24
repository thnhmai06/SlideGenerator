import type { SystemLine } from "@/daemon/contract";

const SHOWN = new Set(["Information", "Warning", "Error", "Critical"]);

/** The lines of the daemon's log that people see. */
export function systemLines(text: string): SystemLine[] {
  return text.split("\n").flatMap((raw) => {
    if (!raw) return [];
    try {
      const line = JSON.parse(raw) as SystemLine;
      return SHOWN.has(line.level) ? [line] : [];
    } catch {
      return []; // cut off by a crash
    }
  });
}
