import { type RefObject, type UIEvent, useEffect, useLayoutEffect, useRef } from "react";

/** How many entries a list shows before it scrolls in its own box. */
const BOX_ROWS = 8;

/**
 * With more than eight entries the list scrolls in its own box. What an open entry holds comes on top of the eight, so
 * opening one never leaves it squeezed into the room of closed rows.
 */
export function useMany(ref: RefObject<HTMLElement | null>, count: number) {
  const place = useRef(0);
  const many = count > BOX_ROWS;
  // A box that was moved in the page, by a search or a new order, goes back to the top without telling.
  useLayoutEffect(() => {
    const list = many ? ref.current : null;
    if (list && list.scrollTop === 0 && place.current > 0) list.scrollTop = place.current;
  });
  // biome-ignore lint/correctness/useExhaustiveDependencies: new entries have to be watched too
  useEffect(() => {
    const list = ref.current;
    if (!list || !many) return;
    // The observer also tells of the entries it starts with, so nothing is measured while drawing.
    const fit = () => {
      const high = [...list.children].map((child) => (child as HTMLElement).offsetHeight);
      const gap = Number.parseFloat(getComputedStyle(list).rowGap) || 0;
      const all = high.reduce((sum, height) => sum + height, 0);
      list.style.maxHeight = `${all + gap * (BOX_ROWS - 1) - (high.length - BOX_ROWS) * Math.min(...high)}px`;
      // Lists nest: a row gives back the room of every scrollbar beside it, so the columns stay put.
      const outer = list.parentElement?.closest<HTMLElement>(".kit-run__many");
      const around = Number.parseFloat(outer?.style.getPropertyValue("--sb") ?? "") || 0;
      list.style.setProperty("--sb", `${list.offsetWidth - list.clientWidth + around}px`);
    };
    const seen = new ResizeObserver(fit);
    for (const child of list.children) seen.observe(child);
    // An empty row is another element once it is drawn.
    const drawn = new MutationObserver((changes) => {
      for (const { addedNodes } of changes) for (const child of addedNodes) seen.observe(child as Element);
    });
    drawn.observe(list, { childList: true });
    return () => {
      seen.disconnect();
      drawn.disconnect();
      list.style.maxHeight = "";
      list.style.removeProperty("--sb");
    };
  }, [ref, many, count]);
  return {
    className: many ? "kit-run__many" : undefined,
    onScroll: (event: UIEvent<HTMLElement>) => {
      if (event.target === event.currentTarget) place.current = event.currentTarget.scrollTop;
    },
  };
}
