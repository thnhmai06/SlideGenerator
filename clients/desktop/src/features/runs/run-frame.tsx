import { type ReactNode, useDeferredValue, useEffect, useRef, useState } from "react";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { classNames } from "@/components/ui/class-names";
import { EmptyState } from "@/components/ui/empty-state";
import { Icon } from "@/components/ui/icon";
import type { IconName } from "@/components/ui/icon-data";
import { Leaving } from "@/components/ui/leaving";
import { PageHead } from "@/components/ui/page-head";
import { pointAt } from "@/components/ui/point-at";
import { SearchField } from "@/components/ui/search-field";
import { Skeleton } from "@/components/ui/skeleton";
import { usePinned } from "@/components/ui/use-pinned";
import type { Name, Run, Status } from "@/daemon/contract";
import { useMirror, useServices, useWords } from "@/services/services";
import {
  type Confirm,
  deleteConfirm,
  type Frame,
  FrameContext,
  RunConfirm,
  stopAllConfirm,
  stopConfirm,
} from "./run-dialogs";
import { RunItem } from "./run-item";
import { isWarning, rowsOf, startedOver } from "./run-log";
import {
  type Age,
  ageOf,
  canPause,
  canResume,
  canStop,
  findRuns,
  hasEnded,
  isFinding,
  NO_FIND,
  runsOf,
  type Sheet,
  sheetsOf,
} from "./runs";
import { openKey, type RunsStore, type RunTab, useRuns, useRunsView } from "./runs-view";
import { StateFilter } from "./state-filter";
import { useGlide } from "./use-glide";
import { useReorder } from "./use-reorder";

const STATES: Record<RunTab, Status[]> = {
  progress: ["Running", "Pending", "Paused"],
  results: ["Complete", "Cancelled", "Failed"],
};

type Place = { sheet: Sheet; id: string; row?: number; line?: number };

/** Where the warnings of some worksheets are, top to bottom, each place once. Their number is the daemon's. */
function warningsIn(view: RunsStore, run: Name, sheets: Sheet[]): Place[] {
  const { logs, live } = view.logs.store.getState();
  return sheets.flatMap((sheet) => {
    const log = logs[run]?.sheets[sheet.key];
    if (!log) return [];
    const over = startedOver(log.own);
    const told = new Set<string>();
    const places: Place[] = [];
    for (const line of log.own) {
      const what = JSON.stringify(line.content);
      if (!isWarning(line) || line.number <= over || told.has(what)) continue;
      told.add(what);
      places.push({ sheet, line: line.number, id: `${sheet.key}\nline${line.number}` });
    }
    for (const { row, lines } of rowsOf(log, sheet, live[sheet.key])) {
      if (lines.some(isWarning)) places.push({ sheet, row, id: `${sheet.key}\n${row}` });
    }
    return places;
  });
}

/** The one frame of Progress and Results: the counts and actions, the search, the status filter and the list. */
export function RunFrame({ tab, empty }: { tab: RunTab; empty: ReactNode }) {
  const words = useWords();
  const { frame: text } = words.runs;
  const view = useRunsView();
  const { mirror } = useServices();
  const progress = tab === "progress";
  const runs = useMirror((now) => now.runs);
  const find = useRuns((now) => now.find[tab]);
  const chosen = useRuns((now) => now.chosen[tab]);
  const whole = useRuns((now) => now.whole);
  const held = useRuns((now) => now.held);
  const sent = useRuns((now) => now.sent);
  const [confirm, setConfirm] = useState<Confirm | null>(null);

  const list = runsOf(runs ?? [], held)[tab];
  const sought = useDeferredValue(find);
  const found = findRuns(list, sought, { whole, held, byMatch: progress });
  const finding = isFinding(sought);

  // #region Jumping to a warning or a failure

  const seen = useRef(found.sheets);
  seen.current = found.sheets;
  const cursor = useRef(new Map<string, string>());
  const [context] = useState<Frame>(() => {
    const go = (scope: string, run: Name, sheets: Sheet[], level: "warn" | "block", back: boolean) => {
      const places =
        level === "warn"
          ? warningsIn(view, run, sheets)
          : sheets.filter((sheet) => sheet.status === "Failed").map((sheet): Place => ({ sheet, id: sheet.key }));
      if (!places.length) return;
      // After the last comes the first again; with Shift the other way round.
      const last = places.findIndex(({ id }) => id === cursor.current.get(scope + level));
      const next = places[back ? (last > 0 ? last : places.length) - 1 : (last + 1) % places.length];
      cursor.current.set(scope + level, next.id);
      const { sheet, row, line } = next;
      if (!seen.current.has(sheet.key)) view.find(tab, NO_FIND);
      view.openIn(openKey.run(tab), run);
      view.openIn(openKey.workbook(run), sheet.workbook);
      if (level === "warn") view.openIn(openKey.worksheet(run, sheet.workbook), sheet.name);
      if (row !== undefined) view.goToRow(sheet.key, row);
      else {
        if (line !== undefined) view.goToLine(sheet.key, line);
        // Once the rows around it have rolled open.
        const place = () => document.querySelector<HTMLElement>(`[data-sheet="${CSS.escape(sheet.key)}"]`);
        const point = (frames: number) => {
          const item = place();
          // A row that was far away is empty until some frames after it was scrolled to.
          if (item && !item.querySelector("button") && frames) {
            item.scrollIntoView({ block: "nearest" });
            requestAnimationFrame(() => point(frames - 1));
          } else if (item) pointAt(item);
        };
        setTimeout(() => point(60), 320);
      }
    };
    return {
      tab,
      ask: setConfirm,
      jump(scope, run, sheets, level, back) {
        const { store } = view.logs;
        if (level !== "warn" || store.getState().logs[run]) return go(scope, run, sheets, level, back);
        // The run was closed: its log is read first.
        view.openIn(openKey.run(tab), run);
        const release = view.logs.watch(run);
        const stop = store.subscribe(({ logs }) => {
          if (!logs[run]) return;
          stop();
          go(scope, run, sheets, level, back);
          release();
        });
      },
    };
  });

  // #endregion

  // #region Order

  const canDrag = progress && !finding && !chosen;
  const queue = canDrag ? list.filter((run) => !hasEnded(run)).map((run) => run.name) : [];
  const handles = useReorder(queue, (moved, before) => view.moveRuns([moved], before));
  const first = useRef(queue[0]);
  first.current = queue[0];
  const [ends] = useState(() => ({
    top: (run: Name) => view.moveRuns([run], first.current ?? null),
    bottom: (run: Name) => view.moveRuns([run], null),
  }));
  const glide = useGlide<HTMLDivElement>(progress && !finding, ".kit-runlist");

  // #endregion

  // #region Choosing

  const choose = (keys: ReadonlySet<string> | null) => view.choose(tab, keys);
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      // A dialog is open, or a log box selects its own text.
      if (event.defaultPrevented || document.querySelector('[aria-modal="true"]')) return;
      const target = event.target as HTMLInputElement;
      const typing = /^(INPUT|TEXTAREA|SELECT)$/.test(target.tagName ?? "") && target.type !== "checkbox";
      if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "a" && !typing && seen.current.size) {
        event.preventDefault();
        view.choose(tab, new Set(seen.current));
      } else if (event.key === "Escape" && view.store.getState().chosen[tab]) view.choose(tab, null);
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [view, tab]);

  // #endregion

  // #region Actions of the bar

  const all = list.flatMap(sheetsOf).filter((sheet) => sent[sheet.key]?.command !== "delete");
  const picked = chosen ? all.filter((sheet) => chosen.has(sheet.key)) : [];
  const only = picked.length > 0;
  const acting = only ? picked : all;
  const ended = new Set(list.filter(hasEnded).map((run) => run.name));
  const hiddenIn = (sheets: Sheet[]) => sheets.filter((sheet) => !found.sheets.has(sheet.key)).length;
  const runsIn = (sheets: Sheet[]) => new Set(sheets.map((sheet) => sheet.run));

  const action = (
    icon: IconName,
    verb: string,
    sheets: Sheet[],
    onClick: () => void,
    { danger, off }: { danger?: boolean; off?: boolean } = {},
  ) =>
    sheets.length ? (
      <Button
        className={classNames("sg-btn--sm", danger && "kit-destroy")}
        aria-disabled={off || undefined}
        onClick={off ? undefined : onClick}
      >
        <Icon name={icon} size={14} />
        <span>{text.action(verb, only ? sheets.length : null)}</span>
      </Button>
    ) : null;

  const resume = acting.filter(canResume);
  let actions: ReactNode;
  if (progress) {
    const pause = acting.filter(canPause);
    const stop = acting.filter((sheet) => canStop(sheet) && !ended.has(sheet.run));
    const off = (sheets: Sheet[]) => sheets.every((sheet) => sent[sheet.key]);
    actions = (
      <>
        {pause.length ? action("pause", text.pause, pause, () => view.pause(pause), { off: off(pause) }) : null}
        {only || !pause.length ? action("play", text.resume, resume, () => view.resume(resume)) : null}
        {action(
          "stop",
          text.stop,
          stop,
          () => {
            const run = () => view.stop(stop);
            setConfirm(
              only
                ? stopConfirm(words, stop.length, hiddenIn(stop), run)
                : stopAllConfirm(words, runsIn(stop).size, stop.length, hiddenIn(stop), run),
            );
          },
          { danger: true, off: off(stop) },
        )}
      </>
    );
  } else {
    actions = (
      <>
        {action("play", text.resume, resume, () => view.retry(resume))}
        {action(
          "delete",
          text.delete,
          acting,
          () => {
            const of = runsIn(acting);
            const gone = (mirror.getState().runs ?? []).filter((run) => of.has(run.name));
            const spec = { runs: gone, sheets: acting, hidden: hiddenIn(acting), all: !only };
            setConfirm(deleteConfirm(words, spec, () => view.remove(gone, acting)));
          },
          { danger: true },
        )}
      </>
    );
  }

  // #endregion

  const loading = runs === null;
  const hasBar = !loading && list.length > 0;
  const bar = useRef<HTMLDivElement>(null);
  usePinned(bar, hasBar);

  const items = found.runs.map((run) => ({ id: run.name, run }));
  const inQueue = new Set(queue);
  const item = ({ run }: { run: Run }) => {
    const queued = inQueue.has(run.name);
    return (
      <RunItem
        run={run}
        hidden={
          found.partly.has(run.name)
            ? sheetsOf(run)
                .filter((sheet) => !found.sheets.has(sheet.key))
                .map((sheet) => sheet.key)
                .join("\t")
            : ""
        }
        partly={found.partly.has(run.name)}
        draggable={queued}
        dragging={handles.dragged === run.name}
        reorder={handles.reorder}
        toTop={queued && queue[0] !== run.name ? ends.top : undefined}
        toBottom={queued && queue.at(-1) !== run.name ? ends.bottom : undefined}
      />
    );
  };
  const rows = (of: typeof items, emptied?: ReactNode) => (
    <Leaving items={of} shown={found.matching} className="kit-runlist" empty={emptied}>
      {item}
    </Leaving>
  );
  const groups = new Map<Age, typeof items>();
  if (!progress && !sought.typed.trim()) {
    const now = new Date();
    for (const entry of items) {
      const age = ageOf(entry.run.finished ?? entry.run.created, now);
      groups.set(age, [...(groups.get(age) ?? []), entry]);
    }
  }
  const running = list.filter((run) => run.status === "Running").length;
  const allChosen = found.sheets.size > 0 && [...found.sheets].every((key) => chosen?.has(key));
  const head = words.runs[tab];

  let body: ReactNode;
  if (loading)
    body = (
      <div className="kit-runlist" aria-busy="true" role="status" aria-label={words.common.loading}>
        {[0, 1, 2].map((row) => (
          <Skeleton key={row} height={54} radius="var(--radius-panel)" />
        ))}
      </div>
    );
  else if (list.length && !found.matching.size)
    body = (
      <EmptyState
        icon="search"
        title={text.noMatch}
        action={<Button onClick={() => view.find(tab, NO_FIND)}>{text.clear}</Button>}
      >
        {text.noMatchText}
      </EmptyState>
    );
  else if (progress)
    body = (
      <div ref={glide} data-draglist="">
        {rows(items, empty)}
      </div>
    );
  else if (sought.typed.trim()) body = rows(items);
  else
    body = groups.size
      ? [...groups].map(([age, entries]) => (
          <section key={age} className="kit-day">
            <h2 className="kit-day__head">{words.runs.age[age]}</h2>
            {rows(entries)}
          </section>
        ))
      : empty;

  return (
    <FrameContext value={context}>
      <div className={`kit-page kit-runpage is-${tab}`}>
        <PageHead icon={progress ? "running" : "checkmark-circle"} title={head.title} subtitle={head.subtitle} />
        {hasBar ? (
          <div ref={bar} className="kit-run__pin">
            <div className="kit-run__top">
              <strong className="kit-sec" role="status">
                {text.counts(progress ? running : 0, list.length)}
              </strong>
              <span className="kit-run__actions">{actions}</span>
            </div>
            <div className="kit-finder">
              <SearchField
                icon
                label={text.search}
                clearLabel={words.common.clearSearch}
                value={find.typed}
                onChange={(typed) => view.find(tab, { typed })}
              />
              <div className="kit-finder__bar">
                <span className="kit-run__pick">
                  {chosen ? (
                    <>
                      <Button
                        className="sg-btn--sm kit-run__unpick"
                        aria-label={text.leave}
                        title={text.leaveTip}
                        onClick={() => choose(null)}
                      >
                        <Icon name="dismiss" size={16} />
                      </Button>
                      <span className="kit-run__all">
                        <Checkbox
                          checked={allChosen}
                          mixed={!allChosen && picked.length > 0}
                          label={text.chooseAll}
                          onChange={(on) => {
                            const next = new Set(chosen);
                            for (const key of found.sheets) on ? next.add(key) : next.delete(key);
                            choose(next);
                          }}
                        />
                      </span>
                      <span className="small" role="status">
                        {text.chosen(runsIn(picked).size, picked.length)}
                      </span>
                    </>
                  ) : (
                    <Button className="sg-btn--sm kit-run__select" onClick={() => choose(new Set())}>
                      {text.choose}
                    </Button>
                  )}
                </span>
                <span className="kit-run__found">
                  <span className="small" role="status">
                    {finding ? text.found(found.matching.size) : ""}
                  </span>
                  <StateFilter
                    options={STATES[tab]}
                    value={find.states}
                    onChange={(states) => view.find(tab, { states })}
                  />
                </span>
              </div>
            </div>
          </div>
        ) : null}
        {body}
      </div>
      {confirm ? <RunConfirm spec={confirm} onClose={() => setConfirm(null)} /> : null}
    </FrameContext>
  );
}
