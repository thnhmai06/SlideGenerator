import { type RefObject, useLayoutEffect } from "react";

/** Tells the page how tall and wide its pinned bar has to be. `has`: the bar is drawn. */
export function usePinned(bar: RefObject<HTMLElement | null>, has: boolean) {
  useLayoutEffect(() => {
    const element = bar.current;
    const page = element?.closest<HTMLElement>(".kit-page");
    if (!has || !element || !page) return;
    const seen = new ResizeObserver(() => {
      page.style.setProperty("--side", getComputedStyle(page).paddingLeft);
      page.style.setProperty("--bar", `${element.offsetHeight}px`);
    });
    seen.observe(page);
    seen.observe(element);
    return () => seen.disconnect();
  }, [bar, has]);
}
