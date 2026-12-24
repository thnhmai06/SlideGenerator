import { memo, useMemo } from "react";
import { Notice } from "@/components/ui/notice";
import type { Name, Worksheet } from "@/daemon/contract";
import { problemHelp, problemText } from "@/i18n/problem-text";
import { fileName, folderOf } from "@/lib/paths";
import { useMirror, useWords } from "@/services/services";
import { OpenMessage, type Reorder, RunFold, useOpen, useRowParts } from "./row-parts";
import { useFrame } from "./run-dialogs";
import { RowLog } from "./run-logs";
import { FileButton, Info, RunRow } from "./run-row";
import { canOpen, hasEnded, isOver, keyOf, type Sheet } from "./runs";
import { openKey, useRuns, useRunsView } from "./runs-view";
import { SheetRows } from "./sheet-rows";

export type SheetItemProps = {
  run: Name;
  /** The run has ended. */
  over: boolean;
  workbook: Name;
  path: string;
  worksheet: Worksheet;
  draggable: boolean;
  dragging: boolean;
  reorder: Reorder;
};

export const SheetItem = memo(function SheetItem(props: SheetItemProps) {
  const { run, over, workbook, path, worksheet, draggable, dragging, reorder } = props;
  const words = useWords();
  const view = useRunsView();
  const { jump } = useFrame();
  const sheet: Sheet = useMemo(
    () => ({ ...worksheet, run, workbook, path, key: keyOf({ run, workbook, worksheet: worksheet.name }) }),
    [worksheet, run, workbook, path],
  );
  const { name, status } = sheet;
  const open = useRuns((now) => now.open[openKey.worksheet(run, workbook)] === name);
  const inApp = useMirror((mirror) => !!mirror.info && sheet.presentation.startsWith(mirror.info.folder));
  const what = words.runs.item.worksheet(name);
  const own = useMemo(() => [sheet], [sheet]);
  const parts = useRowParts({ run, over, sheets: own, visible: own, what });
  const files = useOpen();
  const error = status === "Failed" ? sheet.error : null;
  const reason = status !== "Failed" ? null : error ? problemText(words, error) : words.runs.row.failed;
  const help = error ? problemHelp(words, error, { kept: sheet.current > 0, inApp }) : null;
  return (
    <RunFold
      open={open}
      className="kit-run__file"
      draggable={draggable}
      dragging={dragging}
      gone={parts.gone}
      sheet={sheet.key}
      head={(ref) => (
        <>
          <RunRow
            {...parts.row}
            level={2}
            refBox={ref}
            icon="worksheet"
            name={name}
            mono
            tip={sheet.presentation}
            open={open}
            onToggle={() => view.openIn(openKey.worksheet(run, workbook), open ? null : name)}
            grab={draggable && reorder.grab ? (event) => reorder.grab?.(name, event) : undefined}
            onStep={draggable ? (by, at) => reorder.step(name, by, at) : undefined}
            files={
              <>
                {hasEnded(sheet) ? (
                  <FileButton
                    icon="folder-open"
                    off={parts.gone}
                    label={words.runs.item.openFolder}
                    onClick={() => files.folder(folderOf(sheet.presentation))}
                  />
                ) : null}
                {canOpen(sheet) ? (
                  <FileButton
                    icon="open"
                    off={parts.gone}
                    label={words.runs.item.openFile(fileName(sheet.presentation))}
                    onClick={() => files.presentation(sheet.presentation)}
                  />
                ) : null}
              </>
            }
            info={
              <Info
                warns={sheet.warnings}
                errors={parts.failed}
                reason={reason}
                onJump={(level, back) => jump(sheet.key, run, own, level, back)}
              >
                {parts.status}
              </Info>
            }
          />
          <OpenMessage message={files.message} />
        </>
      )}
    >
      {reason ? (
        <div className="kit-run__why">
          <Notice tone="danger">
            <strong>{reason}</strong>
            {help ? (
              <>
                <br />
                {help}
              </>
            ) : null}
          </Notice>
        </div>
      ) : null}
      <RowLog
        id={sheet.key}
        lines={(state) => state.logs[run]?.sheets[sheet.key]?.own}
        name={name}
        live={!isOver(sheet)}
        rows={10}
        compact
      />
      <SheetRows sheet={sheet} />
    </RunFold>
  );
});
