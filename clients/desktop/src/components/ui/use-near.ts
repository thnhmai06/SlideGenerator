import { type RefObject, useCallback, useLayoutEffect, useState } from "react";

/** Rows are drawn in steps of this many: the step at the top of the box, which shows about eight, and one on each side. */
const STEP = 16;

/**
 * Which rows of a list that scrolls in its own box are near what it shows. The first `count` children are its rows, what
 * comes after them is out of sight. Call `look` when the list has scrolled.
 */
export function useNear(list: RefObject<HTMLElement | null>, count: number) {
  const [step, setStep] = useState(0);
  const look = useCallback(() => {
    const box = list.current;
    if (!box || !count) return;
    const rows = box.children as HTMLCollectionOf<HTMLElement>;
    const top = box.scrollTop + rows[0].offsetTop;
    // The first row that ends below the top of the box.
    let [from, to] = [0, Math.min(count, rows.length) - 1];
    while (from < to) {
      const middle = (from + to) >> 1;
      if (rows[middle].offsetTop + rows[middle].offsetHeight > top) to = middle;
      else from = middle + 1;
    }
    setStep(Math.floor(from / STEP));
  }, [list, count]);
  // Rows that come or go, as in a search, leave others in view without a scroll.
  useLayoutEffect(look, [look]);
  return { isNear: (index: number) => index >= (step - 1) * STEP && index < (step + 2) * STEP, look };
}
