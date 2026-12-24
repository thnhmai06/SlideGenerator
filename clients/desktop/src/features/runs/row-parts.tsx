import { type PointerEvent, type ReactNode, type RefObject, useEffect, useState } from "react";
import { classNames } from "@/components/ui/class-names";
import { useRoll } from "@/components/ui/fold";
import { Notice } from "@/components/ui/notice";
import { ProgressBar } from "@/components/ui/progress-bar";
import { StatusBadge } from "@/components/ui/status-badge";
import { formatCount } from "@/lib/format";
import { fileName, folderOf } from "@/lib/paths";
import { useServices, useWords } from "@/services/services";
import { deleteConfirm, stopConfirm, useFrame } from "./run-dialogs";
import { RowButton, type RunRowProps } from "./run-row";
import { canPause, canResume, canStop, type Sheet, stateOf, totalsOf } from "./runs";
import { underWay, useRuns, useRunsView } from "./runs-view";

/** What the handles of a list do. The object never changes. */
export type Reorder = {
  step: (id: string, by: -1 | 1, at: HTMLElement) => void;
  grab?: (id: string, event: PointerEvent<HTMLElement>) => void;
};

/** `ids` as a set, from one string so that a memo can compare it. */
export const splitKeys = (keys: string): ReadonlySet<string> => new Set(keys ? keys.split("\t") : []);

/**
 * What the row of a run, a workbook or a worksheet shows of the worksheets under it and offers for them. It follows from
 * their state, not from the tab: a run that has ended is a result wherever it stands.
 */
export function useRowParts({
  run,
  over,
  sheets,
  visible,
  what,
}: {
  run: string;
  /** The run has ended. */
  over: boolean;
  /** All of them, those out of sight included. */
  sheets: Sheet[];
  visible: Sheet[];
  what: string;
}) {
  const words = useWords();
  const view = useRunsView();
  const { mirror } = useServices();
  const { tab, ask } = useFrame();
  const under = useRuns((now) => underWay(now.sent, sheets));
  const picked = useRuns((now) => {
    const chosen = now.chosen[tab];
    return chosen ? visible.reduce((count, sheet) => count + (chosen.has(sheet.key) ? 1 : 0), 0) : -1;
  });
  const gone = under === "delete";
  const state = stateOf(sheets);
  const { slides, total, failed } = totalsOf(sheets);
  const hidden = (of: Sheet[]) => {
    const seen = new Set(visible.map((sheet) => sheet.key));
    return of.filter((sheet) => !seen.has(sheet.key)).length;
  };
  const { item } = words.runs;

  let controls: ReactNode[];
  if (!over) {
    const pause = sheets.filter(canPause);
    const resume = sheets.filter(canResume);
    const stop = sheets.filter(canStop);
    controls = [
      pause.length ? (
        <RowButton
          key="pause"
          icon="pause"
          label={item.pause(what)}
          off={under !== null}
          onClick={() => view.pause(pause)}
        />
      ) : resume.length ? (
        <RowButton key="resume" icon="play" label={item.resume(what)} onClick={() => view.resume(resume)} />
      ) : null,
      stop.length ? (
        <RowButton
          key="stop"
          icon="stop"
          danger
          label={item.stop(what)}
          off={under === "stop"}
          onClick={() => ask(stopConfirm(words, stop.length, hidden(stop), () => view.stop(stop)))}
        />
      ) : null,
    ];
  } else {
    const retry = sheets.filter((sheet) => sheet.status === "Failed");
    controls = [
      retry.length ? (
        <RowButton
          key="retry"
          icon="play"
          label={item.resume(what)}
          off={gone}
          onClick={() => (tab === "results" ? view.retry(retry) : view.resume(retry))}
        />
      ) : null,
      <RowButton
        key="delete"
        icon="delete"
        danger
        label={item.remove(what)}
        off={gone}
        onClick={() => {
          const runs = mirror.getState().runs?.filter(({ name }) => name === run) ?? [];
          ask(deleteConfirm(words, { runs, sheets, hidden: hidden(sheets) }, () => view.remove(runs, sheets)));
        }}
      />,
    ];
  }

  const counted = total !== null || state !== "Running";
  const check: RunRowProps["check"] =
    picked < 0
      ? null
      : {
          label: item.choose(what),
          checked: picked > 0 && picked === visible.length,
          mixed: picked > 0 && picked < visible.length,
          disabled: gone,
          onChange: (on) => {
            const next = new Set(view.store.getState().chosen[tab]);
            for (const { key } of visible) on ? next.add(key) : next.delete(key);
            view.choose(tab, next);
          },
        };

  return {
    state,
    failed,
    gone,
    status: (
      <StatusBadge
        status={state}
        label={under ? words.runs.underWay[under] : words.runs.status[state]}
        role={under ? "status" : undefined}
      />
    ),
    row: {
      grip: tab === "progress",
      check,
      gone,
      ctl: controls,
      slides: `${formatCount(slides)}/${total === null ? "?" : formatCount(total)}`,
      bar: (
        <ProgressBar
          label={what}
          className={`is-${state}`}
          value={counted ? slides : undefined}
          total={counted ? total || 1 : undefined}
        />
      ),
      tone: (sheets.some((sheet) => sheet.status === "Running")
        ? "running"
        : over || sheets.every((sheet) => !canStop(sheet))
          ? "done"
          : "idle") as RunRowProps["tone"],
    },
  };
}

// #region Files

/** Opens the files of a row. A missing one is told when it is asked for, never checked before. */
export function useOpen() {
  const { files } = useServices();
  const words = useWords().runs.item;
  const [message, setMessage] = useState<string | null>(null);
  const there = async (path: string) => (await files.modified([path]))[0] !== null;
  return {
    message,
    async folder(path: string) {
      try {
        const found = await there(path);
        setMessage(found ? null : words.noFolder(path, folderOf(path)));
        await files.reveal(found ? path : folderOf(path));
      } catch {
        setMessage(words.noFolder(path, folderOf(path)));
      }
    },
    async presentation(path: string) {
      const missing = words.noFile(fileName(path), folderOf(path));
      try {
        if (!(await there(path))) return setMessage(missing);
        await files.open(path);
        setMessage(null);
      } catch {
        setMessage(missing);
      }
    },
  };
}

export function OpenMessage({ message }: { message: string | null }) {
  return message ? (
    <div className="kit-run__msg">
      <Notice tone="warn">{message}</Notice>
    </div>
  ) : null;
}

// #endregion

/** A row that is going takes the focus along: it goes to the row after it, or the one before. */
function passFocus(row: HTMLElement) {
  if (!row.contains(document.activeElement)) return;
  const names = [...(row.closest(".kit-runpage")?.querySelectorAll<HTMLElement>(".kit-run__name") ?? [])].filter(
    (name) => !row.contains(name) && !name.closest("[inert], [aria-busy]"),
  );
  const after = names.find((name) => row.compareDocumentPosition(name) & Node.DOCUMENT_POSITION_FOLLOWING);
  (after ?? names.at(-1))?.focus();
}

/** Rolls its body open and shut like the steps of New. */
export function RunFold({
  open,
  className,
  head,
  children,
  dragging,
  draggable,
  gone,
  sheet,
}: {
  open: boolean;
  className?: string;
  head: (ref: RefObject<HTMLDivElement | null>) => ReactNode;
  /** Drawn only while the row is open. */
  children: ReactNode;
  dragging?: boolean;
  draggable?: boolean;
  gone?: boolean;
  /** The key of the worksheet of this row. */
  sheet?: string;
}) {
  const [shown, ref] = useRoll<HTMLDivElement>(open, ".kit-run__item", ".kit-run__body");
  useEffect(() => {
    const row = ref.current?.closest<HTMLElement>(".kit-run__item");
    if (gone && row) passFocus(row);
  }, [gone, ref]);
  return (
    <div
      className={classNames("kit-run__item", className, shown && "is-open", dragging && "is-dragging")}
      data-drag={draggable ? "" : undefined}
      data-sheet={sheet}
      aria-busy={gone || undefined}
    >
      {head(ref)}
      {shown ? <div className="kit-run__body">{children}</div> : null}
    </div>
  );
}
