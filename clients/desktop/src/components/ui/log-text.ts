export type LogEntry = { timestamp: string | number; level: string; message: string; error?: string };

const stamp = (at: LogEntry["timestamp"]) => {
  const date = new Date(at);
  return `${date.toLocaleDateString(undefined, { day: "2-digit", month: "2-digit", year: "numeric" })} ${date.toLocaleTimeString(undefined, { hour: "2-digit", minute: "2-digit", second: "2-digit" })}`;
};

/** What a copy button puts on the clipboard for a log. */
export const logText = (lines: LogEntry[]) =>
  lines
    .map(
      (line) =>
        `${stamp(line.timestamp)} ${line.level.toUpperCase()} ${line.message}${line.error ? `\n  ! ${line.error}` : ""}`,
    )
    .join("\n");
