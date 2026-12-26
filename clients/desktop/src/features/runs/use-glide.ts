import { type RefObject, useLayoutEffect, useRef } from "react";
import { EASING, isStill } from "@/components/ui/motion";

/**
 * Entries of a list glide to their new places when their order changes. Both places are worked out from the heights they
 * have now, so one that was opened meanwhile starts from the right spot. Off while searching, where rows roll, and while
 * dragging, where the pointer asks the rows where they are.
 */
export function useGlide<E extends HTMLElement>(on: boolean, within?: string): RefObject<E | null> {
  const ref = useRef<E>(null);
  const was = useRef<{ order: HTMLElement[]; on: boolean }>({ order: [], on });
  useLayoutEffect(() => {
    const list = within ? ref.current?.querySelector(within) : ref.current;
    const order = list ? ([...list.children] as HTMLElement[]) : [];
    const old = was.current;
    was.current = { order, on };
    const [then, now] = [new Set(old.order), new Set(order)];
    const before = old.order.filter((entry) => now.has(entry));
    const after = order.filter((entry) => then.has(entry));
    if (!list || !on || !old.on || before.every((entry, place) => entry === after[place])) return;
    if (document.querySelector(".kit-ghost") || isStill()) return;
    const gap = Number.parseFloat(getComputedStyle(list).rowGap) || 0;
    const high = new Map(after.map((entry) => [entry, entry.offsetHeight]));
    const tops = (all: HTMLElement[]) => {
      let next = 0;
      return new Map(
        all.map((entry) => {
          const top = next;
          const height = high.get(entry);
          if (height) next += height + gap;
          return [entry, top];
        }),
      );
    };
    const from = tops(before);
    const to = tops(after);
    // Of thousands of entries only those are moved that pass through the visible part of the list.
    const [top, bottom] = [list.scrollTop, list.scrollTop + list.clientHeight];
    for (const entry of after) {
      const [start, end] = [from.get(entry) ?? 0, to.get(entry) ?? 0];
      const by = start - end;
      if (by && Math.min(start, end) < bottom && Math.max(start, end) + (high.get(entry) ?? 0) > top)
        entry.animate([{ transform: `translateY(${by}px)` }, { transform: "none" }], { duration: 320, easing: EASING });
    }
  });
  return ref;
}
