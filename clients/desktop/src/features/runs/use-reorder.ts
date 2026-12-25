import { useLayoutEffect, useRef, useState } from "react";
import { useDragOrder } from "@/components/ui/use-drag-order";
import type { Reorder } from "./row-parts";
import { moved } from "./runs";

type Commit = (moved: string, before: string | null) => void;

/**
 * The handles of a list. Moves are applied to the order last sent, which the event may not have brought back yet.
 * `movable` are the ids that have a handle, in shown order; `commit` gets the one that moved and the one it now precedes.
 */
export function useReorder(movable: string[], commit: Commit): { reorder: Reorder; dragged: string | null } {
  const signature = movable.join("\n");
  const sent = useRef({ signature, ids: movable, pending: [] as string[] });
  if (sent.current.signature !== signature) {
    // An event of an earlier move may come after later moves were sent: only an order never asked for replaces them.
    const known = sent.current.pending.indexOf(signature);
    if (known < 0) sent.current = { signature, ids: movable, pending: [] };
    else {
      sent.current.signature = signature;
      sent.current.pending.splice(0, known + 1);
    }
  }
  const latest = useRef(commit);
  latest.current = commit;
  // A row that changes its place loses the focus.
  const stepped = useRef<HTMLElement | null>(null);
  useLayoutEffect(() => {
    if (!signature) return;
    stepped.current?.focus();
    stepped.current = null;
  }, [signature]);
  const move = (from: number, to: number) => {
    const next = moved(sent.current.ids, from, to);
    sent.current.ids = next;
    sent.current.pending.push(next.join("\n"));
    latest.current(next[to], next[to + 1] ?? null);
  };
  const drag = useDragOrder({ item: "[data-drag]", onMove: move });
  const grab = useRef(drag.grab);
  grab.current = drag.grab;
  // Rows are drawn again only when they change, so what they are given never does.
  const [reorder] = useState<Reorder>(() => {
    return {
      grab(id, event) {
        const from = sent.current.ids.indexOf(id);
        if (from >= 0) grab.current(from)(event);
      },
      step(id, by, at) {
        const from = sent.current.ids.indexOf(id);
        if (from < 0 || sent.current.ids[from + by] === undefined) return;
        stepped.current = at;
        move(from, from + by);
      },
    };
  });
  return { reorder, dragged: drag.dragged === null ? null : sent.current.ids[drag.dragged] };
}
