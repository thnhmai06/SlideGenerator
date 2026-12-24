import { useStore } from "zustand";
import { LogBox, type LogBoxProps } from "./log-box";
import type { Line, LogState } from "./run-log";
import { useRunsView } from "./runs-view";

const NONE: Line[] = [];

/** The log box of a row, which alone follows its lines. */
export function RowLog({
  lines,
  ...props
}: Omit<LogBoxProps, "lines"> & { lines: (state: LogState) => Line[] | undefined }) {
  const found = useStore(useRunsView().logs.store, lines);
  return <LogBox {...props} lines={found ?? NONE} />;
}
