import { memo, type PointerEvent, useEffect, useMemo, useRef, useState } from "react";
import { Button } from "@/components/ui/button";
import { classNames } from "@/components/ui/class-names";
import type { Run } from "@/daemon/contract";
import { problemText } from "@/i18n/problem-text";
import { formatDateTime } from "@/lib/format";
import { fileName } from "@/lib/paths";
import { useServices, useWords } from "@/services/services";
import { BookItem } from "./book-item";
import { OpenMessage, type Reorder, RunFold, splitKeys, useOpen, useRowParts } from "./row-parts";
import { useFrame } from "./run-dialogs";
import { RowLog } from "./run-logs";
import { FileButton, Info, RunRow } from "./run-row";
import { bookMove, booksOf, hasEnded, isFinding, isOver, sharedError, sheetsOf } from "./runs";
import { useRuns, useRunsView } from "./runs-view";
import { useGlide } from "./use-glide";
import { useMany } from "./use-many";
import { useReorder } from "./use-reorder";

export type RunItemProps = {
  run: Run;
  /** The keys of its worksheets that are out of sight, joined by tabs. */
  hidden: string;
  /** Only what matches in it is shown. */
  partly: boolean;
  draggable: boolean;
  dragging: boolean;
  reorder: Reorder;
  /** Given while the run can be taken to that end of the queue. */
  toTop?: (run: string) => void;
  toBottom?: (run: string) => void;
};

export const RunItem = memo(function RunItem(props: RunItemProps) {
  const { run, hidden, partly, draggable, dragging, reorder, toTop, toBottom } = props;
  const words = useWords();
  const view = useRunsView();
  const { mirror } = useServices();
  const { tab, jump } = useFrame();
  const open = useRuns((now) => now.open[tab] === run.name);
  const fresh = useRuns((now) => now.fresh.has(run.name));
  const highlight = useRuns((now) => now.highlight === run.name);
  const finding = useRuns((now) => isFinding(now.find[tab]));
  const choosing = useRuns((now) => now.chosen[tab] !== null);
  const over = hasEnded(run);
  const sheets = sheetsOf(run);
  const out = useMemo(() => splitKeys(hidden), [hidden]);
  const visible = useMemo(() => (out.size ? sheets.filter(({ key }) => !out.has(key)) : sheets), [sheets, out]);
  const parts = useRowParts({ run: run.name, over, sheets, visible, what: words.runs.item.run });
  const files = useOpen();
  const reason = sharedError(sheets);
  const books = booksOf(run);
  const shown = books.filter((book) => book.sheets.some(({ key }) => !out.has(key)));
  const names = run.workbooks.map(({ path }) => fileName(path).toLowerCase());

  const canDrag = tab === "progress" && !finding && !choosing;
  const movable = canDrag ? shown.filter((book) => !book.sheets.every(hasEnded)).map((book) => book.name) : [];
  const handles = useReorder(movable, (moved, before) => {
    const now = mirror.getState().runs?.find((item) => item.name === run.name);
    if (now) view.moveSheets(run.name, bookMove(now, moved, before));
  });
  const list = useGlide<HTMLDivElement>(!finding);
  const many = useMany(list, open ? shown.length : 0);

  useEffect(() => (open ? view.logs.watch(run.name) : undefined), [open, view, run.name]);

  const box = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (!highlight) return;
    // Rows a cleared search is bringing back still have no height: settle them, or there is nowhere to scroll to.
    for (const animation of box.current?.closest(".kit-runpage")?.getAnimations({ subtree: true }) ?? []) {
      const target = (animation.effect as KeyframeEffect | null)?.target;
      if (target?.classList.contains("kit-leaving")) animation.finish();
    }
    box.current?.scrollIntoView({ block: "center" });
  }, [highlight]);

  /* A tab shows on the side the pointer goes to: from the progress count rightward, or from the run's icon leftward. It
     stays while the pointer is level with the run's own row, or on the tab itself. */
  const [near, setNear] = useState<"top" | "bottom" | null>(null);
  const reach = (event: PointerEvent<HTMLDivElement>) => {
    if ((event.target as Element).closest(".kit-move")) return;
    const within = event.currentTarget;
    const edge = (part: string) => within.querySelector(part)?.getBoundingClientRect();
    const row = edge('[data-level="0"]');
    if (!row || event.clientY < row.top || event.clientY > row.bottom) return setNear(null);
    if (event.clientX >= (edge(".kit-run__slides")?.left ?? Number.POSITIVE_INFINITY)) setNear("bottom");
    else if (event.clientX <= (edge(".kit-run__icon")?.right ?? 0)) setNear("top");
  };

  const ended = over && run.finished;
  const at = formatDateTime(ended ? (run.finished as string) : run.created);
  const tip = words.runs.item.tip(
    formatDateTime(run.created),
    run.finished ? { at: formatDateTime(run.finished), failed: run.status === "Failed" } : null,
    run.saveFolder,
  );
  const { item } = words.runs;
  const mover = (side: "top" | "bottom", move: (run: string) => void) => {
    const label = side === "top" ? item.toTopOf(run.name) : item.toBottomOf(run.name);
    const [first, second, third] = side === "top" ? item.toTop : item.toBottom;
    return (
      <button
        type="button"
        className={`kit-move kit-move--${side === "top" ? "start" : "end"}`}
        aria-label={label}
        title={side === "top" ? item.toTopTip : item.toBottomTip}
        onClick={() => {
          setNear(null);
          move(run.name);
        }}
      >
        <svg className="kit-move__arrow" viewBox="0 0 12 40" width="12" height="40" aria-hidden="true">
          <path d={side === "bottom" ? "M6 1v36M1.5 32.5 6 37.5l4.5-5" : "M6 39V3M1.5 7.5 6 2.5l4.5 5"} />
        </svg>
        <span>
          {first}
          <br />
          {second}
          <br />
          {third}
        </span>
      </button>
    );
  };

  return (
    <div
      ref={box}
      data-run={run.name}
      className={near && !dragging ? `is-near-${near === "top" ? "start" : "end"}` : undefined}
      onPointerMove={toTop || toBottom ? reach : undefined}
      onPointerLeave={() => setNear(null)}
    >
      <RunFold
        open={open}
        draggable={draggable}
        dragging={dragging}
        gone={parts.gone}
        className={classNames("kit-box kit-run", run.status === "Failed" && "is-error", highlight && "is-new")}
        head={(ref) => (
          <>
            <RunRow
              {...parts.row}
              level={0}
              refBox={ref}
              icon="workflow"
              name={run.name}
              tip={tip}
              open={open}
              onToggle={() => view.toggleRun(tab, run.name)}
              grab={draggable && reorder.grab ? (event) => reorder.grab?.(run.name, event) : undefined}
              onStep={draggable ? (by, place) => reorder.step(run.name, by, place) : undefined}
              after={
                <span
                  className={classNames("kit-run__start small muted", ended && "kit-run__when")}
                  title={!ended ? item.started : run.status === "Failed" ? item.failedAt : item.finishedAt}
                >
                  {at}
                </span>
              }
              files={
                over ? (
                  <FileButton
                    icon="folder-open"
                    off={parts.gone}
                    label={item.openFolderOf(run.saveFolder)}
                    onClick={() => files.folder(run.saveFolder)}
                  />
                ) : null
              }
              info={
                <Info
                  warns={run.warnings}
                  errors={parts.failed}
                  inside={parts.failed > 0 && parts.state !== "Failed"}
                  reason={reason ? problemText(words, reason) : null}
                  onJump={(level, back) =>
                    jump(
                      run.name,
                      run.name,
                      books.flatMap((book) => book.sheets),
                      level,
                      back,
                    )
                  }
                >
                  {parts.status}
                  {partly ? <span className="small muted">{words.runs.row.matching(visible.length)}</span> : null}
                  {fresh && !open ? (
                    <span
                      className="kit-newdot"
                      role="img"
                      aria-label={over ? words.runs.row.newResult : words.runs.row.newRun}
                    />
                  ) : null}
                </Info>
              }
            />
            <OpenMessage message={files.message} />
          </>
        )}
      >
        <RowLog
          id={run.name}
          lines={(state) => state.logs[run.name]?.own}
          name={run.name}
          live={!sheets.every(isOver)}
          rows={10}
          compact
        />
        <div ref={list} data-draglist="" {...many}>
          {shown.map((book) => {
            const workbook = run.workbooks.find(({ name }) => name === book.name);
            const file = fileName(book.path).toLowerCase();
            return workbook ? (
              <BookItem
                key={book.name}
                run={run.name}
                over={over}
                workbook={workbook}
                order={book.sheets.map((sheet) => sheet.name).join("\t")}
                hidden={hidden}
                twin={names.filter((other) => other === file).length > 1}
                draggable={movable.includes(book.name)}
                dragging={handles.dragged === book.name}
                reorder={handles.reorder}
              />
            ) : null;
          })}
        </div>
        {visible.length < sheets.length ? (
          <p className="kit-run__hidden small muted">
            {item.hidden(sheets.length - visible.length)}{" "}
            <Button className="sg-btn--sm" onClick={() => view.showWhole(run.name)}>
              {item.showAll}
            </Button>
          </p>
        ) : null}
      </RunFold>
      {toTop ? mover("top", toTop) : null}
      {toBottom ? mover("bottom", toBottom) : null}
    </div>
  );
});
