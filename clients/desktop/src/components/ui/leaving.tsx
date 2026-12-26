import { type ReactNode, useLayoutEffect, useReducer, useRef, useState } from "react";
import { EASING, isStill } from "./motion";

type Row<T> = { item: T; out?: boolean };

export type LeavingProps<T> = {
  items: T[];
  /** The ids that match a search. The others are hidden and keep their state. Left out: all are shown. */
  shown?: ReadonlySet<string>;
  className?: string;
  /** Shown once the last item is gone. */
  empty?: ReactNode;
  children: (item: T) => ReactNode;
};

/** A list whose items roll up when they are taken out. One put in the place of another does not roll. */
export function Leaving<T extends { id: string }>({
  items,
  shown,
  className,
  empty = null,
  children,
}: LeavingProps<T>) {
  const rows = useRef<Row<T>[]>([]);
  const [, redraw] = useReducer((count: number) => count + 1, 0);
  const turning = useRef<Turn[]>([]);

  // A row on its way out keeps its place while it goes.
  const next: Row<T>[] = items.map((item) => ({ item }));
  const here = new Set(items.map((item) => item.id));
  const fewer = items.length < rows.current.filter((row) => !row.out).length;
  rows.current.forEach((row, index) => {
    if (here.has(row.item.id) || !(row.out || fewer)) return;
    const above = rows.current[index - 1];
    const place = above ? next.findIndex(({ item }) => item.id === above.item.id) + 1 : 0;
    next.splice(place, 0, { item: row.item, out: true });
  });
  useLayoutEffect(() => {
    rows.current = next;
  });
  // The rows have told which of them come and go. All are shown, then all are measured, then all move: one after the other
  // would lay the page out for each.
  useLayoutEffect(() => {
    const turns = turning.current.splice(0);
    for (const { row } of turns) row.hidden = false;
    const seen = turns.map(({ row }): Frames | null => {
      const { top, bottom } = row.getBoundingClientRect();
      return bottom >= 0 && top <= window.innerHeight ? [open(row), shut(row)] : null;
    });
    turns.forEach(({ start }, index) => {
      start(seen[index]);
    });
  });

  if (!next.length) return empty;
  const list = next.map(({ item, out }) => (
    <LeavingRow
      key={item.id}
      out={!!out}
      hidden={!!shown && !out && !shown.has(item.id)}
      turning={turning.current}
      onGone={() => {
        rows.current = rows.current.filter((row) => row.item.id !== item.id);
        redraw();
      }}
    >
      {children(item)}
    </LeavingRow>
  ));
  return className ? <div className={className}>{list}</div> : list;
}

type Frames = [ReturnType<typeof open>, ReturnType<typeof shut>];
/** A row that comes or goes in a search. Without frames nobody can see it, and it does so at once. */
type Turn = { row: HTMLElement; start: (frames: Frames | null) => void };
type RowProps = { out: boolean; hidden: boolean; turning: Turn[]; onGone: () => void; children: ReactNode };

function LeavingRow({ out, hidden, turning, onGone, children }: RowProps) {
  const ref = useRef<HTMLDivElement>(null);
  const gone = useRef(onGone);
  gone.current = onGone;
  const [away, setAway] = useState(hidden);
  const wasHidden = useRef(hidden);

  useLayoutEffect(() => {
    const row = ref.current;
    if (!row || wasHidden.current === hidden) return;
    wasHidden.current = hidden;
    if (isStill()) {
      setAway(hidden);
      return;
    }
    if (!hidden) setAway(false);
    let roll: Animation | undefined;
    turning.push({
      row,
      start(frames) {
        if (!frames) {
          row.hidden = hidden;
          setAway(hidden);
          return;
        }
        const [from, to] = [
          { ...frames[0], transform: "none" },
          { ...frames[1], transform: "translateY(-16px)" },
        ];
        roll = row.animate(hidden ? [from, to] : [to, from], {
          duration: 260,
          easing: EASING,
          fill: hidden ? "forwards" : "none",
        });
        if (hidden) roll.onfinish = () => setAway(true);
      },
    });
    return () => roll?.cancel();
  }, [hidden, turning]);

  useLayoutEffect(() => {
    const row = ref.current;
    if (!out || !row) return;
    if (isStill()) {
      gone.current();
      return;
    }
    const roll = row.animate([open(row), shut(row)], { duration: 220, easing: EASING, fill: "forwards" });
    roll.onfinish = () => gone.current();
    return () => roll.cancel();
  }, [out]);

  return (
    <div ref={ref} className="kit-leaving" hidden={away} inert={out || hidden}>
      {children}
    </div>
  );
}

const open = (row: HTMLElement) => ({
  height: `${row.offsetHeight}px`,
  marginBottom: "0px",
  opacity: 1,
  overflow: "hidden",
});
/** The gap of the list goes with the row. */
function shut(row: HTMLElement) {
  const gap = Number.parseFloat(getComputedStyle(row.parentElement as HTMLElement).rowGap) || 0;
  return { height: "0px", marginBottom: `${-gap}px`, opacity: 0, overflow: "hidden" };
}
