import { memo, useMemo } from "react";
import { useNear } from "@/components/ui/use-near";
import type { Name, Workbook } from "@/daemon/contract";
import { problemText } from "@/i18n/problem-text";
import { fileName, folderOf } from "@/lib/paths";
import { useServices, useWords } from "@/services/services";
import { OpenMessage, type Reorder, RunFold, splitKeys, useOpen, useRowParts } from "./row-parts";
import { useFrame } from "./run-dialogs";
import { RowLog } from "./run-logs";
import { FileButton, Info, RunRow } from "./run-row";
import { hasEnded, isFinding, isOver, keyOf, type Sheet, sharedError, sheetMove } from "./runs";
import { openKey, useRuns, useRunsView } from "./runs-view";
import { SheetPlace } from "./sheet-place";
import { useGlide } from "./use-glide";
import { useMany } from "./use-many";
import { useReorder } from "./use-reorder";

export type BookItemProps = {
  run: Name;
  /** The run has ended. */
  over: boolean;
  workbook: Workbook;
  /** The names of its worksheets in the order they are shown, joined by tabs. */
  order: string;
  /** The keys of the worksheets of the run that are out of sight, joined by tabs. */
  hidden: string;
  /** Another workbook of the run has the same file name. */
  twin: boolean;
  draggable: boolean;
  dragging: boolean;
  reorder: Reorder;
};

export const BookItem = memo(function BookItem(props: BookItemProps) {
  const { run, over, workbook, order, hidden, twin, draggable, dragging, reorder } = props;
  const { name, path } = workbook;
  const words = useWords();
  const view = useRunsView();
  const { mirror } = useServices();
  const { tab, jump } = useFrame();
  const open = useRuns((now) => now.open[openKey.workbook(run)] === name);
  const openSheet = useRuns((now) => now.open[openKey.worksheet(run, name)]);
  const finding = useRuns((now) => isFinding(now.find[tab]));
  const choosing = useRuns((now) => now.chosen[tab] !== null);
  // The objects of the daemon, which stay the same while nothing in them changes.
  const own = useMemo(() => new Map(workbook.worksheets.map((sheet) => [sheet.name, sheet])), [workbook]);
  const sheets = useMemo(() => {
    return order.split("\t").flatMap((sheet): Sheet[] => {
      const found = own.get(sheet);
      return found
        ? [{ ...found, run, workbook: name, path, key: keyOf({ run, workbook: name, worksheet: sheet }) }]
        : [];
    });
  }, [own, order, run, name, path]);
  const visible = useMemo(() => {
    const out = splitKeys(hidden);
    return out.size ? sheets.filter((sheet) => !out.has(sheet.key)) : sheets;
  }, [sheets, hidden]);
  const what = words.runs.item.workbook(name);
  const parts = useRowParts({ run, over, sheets, visible, what });
  const files = useOpen();
  const reason = sharedError(sheets);
  // What has a handle: the worksheets that can still take a turn.
  const canDrag = tab === "progress" && !finding && !choosing;
  const movable = canDrag ? sheets.filter((sheet) => !hasEnded(sheet)).map((sheet) => sheet.name) : [];
  const canMove = new Set(movable);
  const handles = useReorder(movable, (moved, before) => {
    const now = mirror.getState().runs?.find((item) => item.name === run);
    if (now) view.moveSheets(run, sheetMove(now, { workbook: name, worksheet: moved }, before));
  });
  const list = useGlide<HTMLDivElement>(!finding);
  const many = useMany(list, open ? visible.length : 0);
  const { isNear, look } = useNear(list, open ? visible.length : 0);
  return (
    <RunFold
      open={open}
      draggable={draggable}
      dragging={dragging}
      gone={parts.gone}
      head={(ref) => (
        <>
          <RunRow
            {...parts.row}
            level={1}
            refBox={ref}
            icon="workbook"
            name={name}
            mono
            tip={path}
            open={open}
            after={
              twin ? (
                <span className="kit-run__where small muted" title={path}>
                  {folderOf(path).split(/[\\/]/).slice(-2).join("/")}
                </span>
              ) : null
            }
            onToggle={() => view.openIn(openKey.workbook(run), open ? null : name)}
            grab={draggable ? (event) => reorder.grab(name, event) : undefined}
            onStep={draggable ? (by, at) => reorder.step(name, by, at) : undefined}
            files={
              sheets.every(hasEnded) && sheets[0] ? (
                <FileButton
                  icon="folder-open"
                  off={parts.gone}
                  label={words.runs.item.openFolderOf(folderOf(sheets[0].presentation))}
                  onClick={() => files.folder(folderOf(sheets[0].presentation))}
                />
              ) : null
            }
            info={
              <Info
                warns={workbook.warnings}
                errors={parts.failed}
                inside={parts.failed > 0 && parts.state !== "Failed"}
                reason={reason ? problemText(words, reason) : null}
                onJump={(level, back) => jump(`${run}\n${name}`, run, sheets, level, back)}
              >
                {parts.status}
              </Info>
            }
          />
          <OpenMessage message={files.message} />
        </>
      )}
    >
      <RowLog
        id={`${run}\n${name}`}
        lines={(state) => state.logs[run]?.books[name]}
        name={name}
        workbook={fileName(path)}
        live={!sheets.every(isOver)}
        rows={10}
        compact
      />
      <div
        ref={list}
        data-draglist=""
        className={many.className}
        onScroll={(event) => {
          many.onScroll(event);
          if (event.target === event.currentTarget) look();
        }}
      >
        {visible.map((sheet, index) => (
          <SheetPlace
            key={sheet.name}
            near={isNear(index) || openSheet === sheet.name}
            run={run}
            over={over}
            workbook={name}
            path={path}
            worksheet={own.get(sheet.name) ?? sheet}
            draggable={canMove.has(sheet.name)}
            dragging={handles.dragged === sheet.name}
            reorder={handles.reorder}
          />
        ))}
      </div>
    </RunFold>
  );
});
