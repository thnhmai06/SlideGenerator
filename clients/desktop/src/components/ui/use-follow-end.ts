import { type RefObject, useCallback, useLayoutEffect, useRef } from "react";

/** Keeps a scrolling box at its end while it is there. Once it was scrolled up it stays where the reader put it. */
export function useFollowEnd(box: RefObject<HTMLElement | null>, startAtEnd: boolean) {
  const atEnd = useRef(startAtEnd);
  const place = useRef(0);
  useLayoutEffect(() => {
    const element = box.current;
    if (!element) return;
    if (atEnd.current) place.current = element.scrollHeight - element.clientHeight;
    // A box that was moved in the page is back at its top without having told.
    if (atEnd.current || element.scrollTop === 0) element.scrollTop = place.current;
  });
  return {
    onScroll: useCallback(() => {
      const element = box.current;
      if (!element) return;
      place.current = element.scrollTop;
      atEnd.current = element.scrollHeight - element.scrollTop - element.clientHeight < 4;
    }, [box]),
    /** Shows this place instead, and stays there. */
    goTo: useCallback(
      (top: number) => {
        const element = box.current;
        if (!element) return;
        atEnd.current = false;
        element.scrollTop = top;
        place.current = element.scrollTop;
      },
      [box],
    ),
  };
}
