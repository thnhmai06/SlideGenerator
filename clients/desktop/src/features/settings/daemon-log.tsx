import { useEffect, useMemo, useState } from "react";
import { Icon } from "@/components/ui/icon";
import { CopyLog, type LogEntry, LogLines } from "@/components/ui/log-lines";
import { Why } from "@/components/ui/why";
import type { SystemLine } from "@/daemon/contract";
import { formatCount } from "@/lib/format";
import { useMirror, useServices, useWords } from "@/services/services";
import { systemLines } from "./system-log";

const ROWS = 16;
const LINE = 20;
const READ_DELAY = 100;

/** The daemon's own log, followed while it is looked at. An event only says that there is more to read. */
export function DaemonLog() {
  const words = useWords();
  const text = words.log.box;
  const lines = useSystemLog();
  const [at, setAt] = useState<{ number: number } | null>(null);
  const entries: LogEntry[] = useMemo(() => lines.map(({ message, ...line }) => ({ ...line, text: message })), [lines]);

  /** To the next one, after the last back to the first; with Shift the other way. */
  const count = (level: "warn" | "block") => {
    const list = lines.filter((line) =>
      level === "warn" ? line.level === "Warning" : line.level === "Error" || line.level === "Critical",
    );
    if (!list.length) return null;
    return (
      <Why
        level={level}
        title={text.level[level]}
        text={text.jump[level]}
        aria-label={text.goTo(text.count[level](list.length))}
        className={`kit-jump kit-jump--${level}`}
        onClick={(event) => {
          const now = list.findIndex((line) => line.number === at?.number);
          const next = event.shiftKey ? (now > 0 ? now : list.length) - 1 : (now + 1) % list.length;
          setAt({ number: list[next].number });
        }}
      >
        <Icon name={level === "block" ? "error-circle" : "warning"} size={14} filled /> {formatCount(list.length)}
      </Why>
    );
  };

  return (
    <div className="kit-log is-full">
      <div className="kit-log__head">
        <span className="kit-log__title">{text.title}</span>
        {count("warn")}
        {count("block")}
        {entries.length ? <CopyLog entries={entries} label={text.copy} doneLabel={text.copied} /> : null}
      </div>
      <LogLines
        entries={entries}
        label={text.of(words.settings.logName)}
        empty={text.none}
        height={ROWS * LINE + 24}
        startAtEnd
        at={at}
      />
    </div>
  );
}

function useSystemLog(): SystemLine[] {
  const { client, files } = useServices();
  const path = useMirror((mirror) => mirror.info?.logPath);
  const [lines, setLines] = useState<SystemLine[]>([]);
  useEffect(() => {
    if (!path) return;
    let all: SystemLine[] = [];
    let end = 0;
    let reading = false;
    let again = false;
    let over = false;
    let due: ReturnType<typeof setTimeout> | undefined;
    const read = async () => {
      if (reading) {
        again = true;
        return;
      }
      reading = true;
      try {
        do {
          again = false;
          for (;;) {
            const next = await files.readLog(path, end);
            if (over) return;
            if (next.end === end) break;
            if (next.end < end) all = [];
            end = next.end;
            all = all.concat(systemLines(next.text));
            setLines(all);
          }
        } while (again);
      } catch {
        // Not there now. The next event tries again.
      } finally {
        reading = false;
      }
    };
    setLines(all);
    void read();
    const stop = client.on("daemon.logged", () => {
      due ??= setTimeout(() => {
        due = undefined;
        void read();
      }, READ_DELAY);
    });
    return () => {
      over = true;
      clearTimeout(due);
      stop();
    };
  }, [client, files, path]);
  return lines;
}
