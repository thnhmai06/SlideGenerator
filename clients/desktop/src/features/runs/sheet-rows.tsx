import { type KeyboardEvent, useCallback, useEffect, useId, useLayoutEffect, useMemo, useRef, useState } from "react";
import { useStore } from "zustand";
import { classNames } from "@/components/ui/class-names";
import { isStill } from "@/components/ui/motion";
import { pointAt } from "@/components/ui/point-at";
import { StatusBadge } from "@/components/ui/status-badge";
import { useFollowEnd } from "@/components/ui/use-follow-end";
import { VirtualList } from "@/components/ui/virtual-list";
import { formatNumber } from "@/lib/format";
import { useWords } from "@/services/services";
import { LogBox } from "./log-box";
import { isError, isWarning, type Row, rowsOf } from "./run-log";
import { Info, RunRow } from "./run-row";
import type { Sheet } from "./runs";
import { openKey, useRuns, useRunsView } from "./runs-view";

const ROW = 38;
const MOST = 10 * ROW;
const ROLL = 240;

const rowIn = (list: HTMLElement | null, row: number) => list?.querySelector<HTMLElement>(`[data-logrow="${row}"]`);

/** The rows of a worksheet that are made or being made, each with its log. */
export function SheetRows({ sheet }: { sheet: Sheet }) {
  const words = useWords().log.rows;
  const view = useRunsView();
  const log = useStore(view.logs.store, ({ logs }) => logs[sheet.run]?.sheets[sheet.key]);
  const live = useStore(view.logs.store, (now) => now.live[sheet.key]);
  const openRow = useRuns((now) => now.open[openKey.row(sheet.key)] ?? null) as number | null;
  const wanted = useRuns((now) => (now.row?.sheet === sheet.key ? now.row : null));
  const { status, current } = sheet;
  const rows = useMemo(() => rowsOf(log, { status, current }, live), [log, status, current, live]);

  // The open row is as high as its log, so it is measured.
  const [openHeight, setOpenHeight] = useState(ROW);
  const openIndex = openRow === null ? -1 : rows.findIndex(({ row }) => row === openRow);
  const heightOf = useCallback((index: number) => (index === openIndex ? openHeight : ROW), [openIndex, openHeight]);
  const height = Math.min(rows.length * ROW + (openIndex < 0 ? 0 : openHeight - ROW), MOST);

  const root = useRef<HTMLDivElement>(null);
  const list = useRef<HTMLDivElement>(null);
  const { onScroll, goTo } = useFollowEnd(list, status === "Running");
  // biome-ignore lint/correctness/useExhaustiveDependencies: a new line makes the open row higher, a new height the scrollbar
  useLayoutEffect(() => {
    const box = list.current;
    if (!box) return;
    // The scrollbar takes room from the rows; they give it back from their padding, so the columns stay put.
    const outer = root.current?.closest<HTMLElement>(".kit-run__many");
    const bar =
      box.offsetWidth - box.clientWidth + (Number.parseFloat(outer?.style.getPropertyValue("--sb") ?? "") || 0);
    root.current?.style.setProperty("--sb", `${bar}px`);
    const open = openRow === null ? null : rowIn(box, openRow);
    if (open) setOpenHeight(open.offsetHeight + 1);
  }, [openRow, rows, height]);

  // While a row rolls open or shut the places of all rows glide, and the log of the one shutting stays.
  const [last, setLast] = useState(openRow);
  const [shutting, setShutting] = useState<{ row: number | null } | null>(null);
  if (last !== openRow) {
    setLast(openRow);
    if (!isStill()) setShutting({ row: last });
  }
  useEffect(() => {
    if (!shutting) return;
    const timer = setTimeout(() => setShutting(null), ROLL);
    return () => clearTimeout(timer);
  }, [shutting]);

  /** The list draws a row only some frames after it was scrolled to, more of them on a busy machine. */
  const whenDrawn = (row: number, act: (element: HTMLElement) => void, frames = 60) =>
    requestAnimationFrame(() => {
      const element = rowIn(list.current, row);
      if (element) act(element);
      else if (frames) whenDrawn(row, act, frames - 1);
    });

  // A row that is wanted from elsewhere comes to the middle once the worksheet has opened and its log is there.
  const [reached, setReached] = useState(0);
  const wantedIndex = wanted && wanted.turn !== reached ? rows.findIndex(({ row }) => row === wanted.row) : -1;
  // biome-ignore lint/correctness/useExhaustiveDependencies: only a new wish moves the list, not a row that was added
  useEffect(() => {
    if (!wanted || wantedIndex < 0) return;
    const timer = setTimeout(() => {
      goTo(wantedIndex * ROW - (MOST - openHeight) / 2);
      whenDrawn(wanted.row, pointAt);
      setReached(wanted.turn);
    }, ROLL + 60);
    return () => clearTimeout(timer);
  }, [wanted, wantedIndex < 0]);

  const jump = (row: number, focus: boolean) => {
    view.openIn(openKey.row(sheet.key), row);
    // Two rows above it stay in view. Once more when its log is measured: only then can the last ones come up far enough.
    const there = () => goTo((rows.findIndex((item) => item.row === row) - 2) * ROW);
    there();
    setTimeout(() => {
      there();
      whenDrawn(row, (element) => {
        if (focus) pointAt(element);
        else element.animate([{ background: "var(--accent-muted)" }, { background: "transparent" }], 1200);
      });
    }, 80);
  };

  if (!rows.length) return null;
  return (
    <div ref={root} className={classNames("kit-run__rows", shutting && "is-rolling")}>
      {rows.length * ROW > MOST ? (
        <RowJump rows={rows} total={sheet.total ?? 0} sheet={sheet.name} openRow={openRow} onGo={jump} />
      ) : null}
      <VirtualList
        ref={list}
        count={rows.length}
        height={height}
        itemHeight={heightOf}
        aria-label={words.of(sheet.name)}
        onScroll={onScroll}
        renderItem={(index) => {
          const item = rows[index];
          const open = item.row === openRow;
          return (
            <SheetRow
              item={item}
              sheet={sheet}
              open={open}
              shutting={shutting?.row === item.row}
              onToggle={() => view.openIn(openKey.row(sheet.key), open ? null : item.row)}
            />
          );
        }}
      />
    </div>
  );
}

type SheetRowProps = { item: Row; sheet: Sheet; open: boolean; shutting: boolean; onToggle: () => void };

function SheetRow({ item, sheet, open, shutting, onToggle }: SheetRowProps) {
  const words = useWords().log.rows;
  const { row, slide, lines, live } = item;
  // A row made again tells of its last making.
  const attempt = lines.reduce((most, line) => Math.max(most, line.attempt), 0);
  const now = lines.filter((line) => line.attempt === attempt);
  const failed = now.filter(isError).length;
  const state = failed ? "Error" : live ? "Processing" : "Done";
  return (
    <div className="kit-run__row" data-logrow={row}>
      <RunRow
        level={3}
        slide={slide}
        icon="slide"
        name={words.name(formatNumber(row))}
        open={open}
        onToggle={onToggle}
        files={null}
        info={
          <Info warns={now.filter(isWarning).length} errors={failed} onJump={onToggle}>
            <StatusBadge status={state} label={live && !failed ? words.stage[live.stage] : words.state[state]} />
          </Info>
        }
        slides=""
        bar={null}
        ctl={[null, null]}
      />
      {open || shutting ? (
        <LogBox
          id={`${sheet.key}\n${row}`}
          lines={lines}
          live
          name={`${words.name(formatNumber(row))} · ${sheet.name}`}
          rows={4}
        />
      ) : null}
    </div>
  );
}

type RowJumpProps = {
  rows: Row[];
  total: number;
  sheet: string;
  openRow: number | null;
  onGo: (row: number, focus: boolean) => void;
};

/** Goes to a row by its number: after a short rest the list follows what was typed. Enter does it at once, focus included. */
function RowJump({ rows, total, sheet, openRow, onGo }: RowJumpProps) {
  const words = useWords().log.rows;
  const help = useId();
  const [typed, setTyped] = useState(openRow ? String(openRow) : "");
  const [last, setLast] = useState(openRow);
  if (last !== openRow) {
    setLast(openRow);
    if (openRow) setTyped(String(openRow));
  }
  const first = rows[0].row;
  const end = rows[rows.length - 1].row;
  const all = first + Math.max(rows.length, total) - 1;
  const has = (row: number) => rows.some((item) => item.row === row);
  const row = Number(typed);
  const wrong = typed !== "" && !has(row);

  const rest = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);
  useEffect(() => () => clearTimeout(rest.current), []);
  const go = (value: string, now: boolean) => {
    clearTimeout(rest.current);
    const to = Number(value);
    if (value === "" || !has(to)) return;
    if (now) onGo(to, true);
    else rest.current = setTimeout(() => onGo(to, false), 350);
  };
  const [from, to] = [formatNumber(first), formatNumber(end)];
  return (
    <div className="kit-run__jump">
      <label>
        {words.goTo}{" "}
        <input
          className="kit-num"
          inputMode="numeric"
          maxLength={9}
          value={typed}
          aria-label={words.goToOf(sheet)}
          aria-invalid={wrong || undefined}
          aria-describedby={help}
          onChange={(event) => {
            const digits = event.target.value.replace(/\D/g, "");
            setTyped(digits);
            go(digits, false);
          }}
          onKeyDown={(event: KeyboardEvent) => {
            if (event.key === "Enter") go(typed, true);
          }}
        />
      </label>
      <span id={help} role="status" className={wrong ? "is-wrong" : undefined}>
        {!wrong
          ? words.range(first > 1 ? from : null, to)
          : row > end && row <= all
            ? words.notMade(formatNumber(row))
            : words.outside(from, formatNumber(all))}
      </span>
    </div>
  );
}
