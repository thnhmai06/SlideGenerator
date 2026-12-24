import type { Line } from "./run-log";

export type LogBoxProps = {
  /** The key of what the log belongs to, unique among all logs. */
  id: string;
  lines: Line[];
  /** Named for a screen reader. */
  name: string;
  /** The file name of the workbook, for the lines of one. */
  workbook?: string;
  /** Lines can still come. */
  live: boolean;
  /** How many lines are in sight when all are shown. */
  rows: number;
  /** Shows the newest lines only, until it is pressed. */
  compact?: boolean;
};

export function LogBox(_: LogBoxProps) {
  return null;
}
