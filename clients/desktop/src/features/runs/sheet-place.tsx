import { memo, type RefObject, useCallback, useLayoutEffect, useState } from "react";
import { keyOf } from "./runs";
import { SheetItem, type SheetItemProps } from "./sheet-item";

/** Rows are drawn in steps of this many: the step at the top of the box, which shows about eight, and one on each side. */
const STEP = 16;

/** Which of `count` rows of a list that scrolls in its own box are near what it shows. Call `look` when it has scrolled. */
export function useNear(list: RefObject<HTMLElement | null>, count: number) {
  const [step, setStep] = useState(0);
  const look = useCallback(() => {
    const box = list.current;
    if (!box?.firstElementChild) return;
    const rows = box.children as HTMLCollectionOf<HTMLElement>;
    const top = box.scrollTop + rows[0].offsetTop;
    // The first row that ends below the top of the box.
    let [from, to] = [0, rows.length - 1];
    while (from < to) {
      const middle = (from + to) >> 1;
      if (rows[middle].offsetTop + rows[middle].offsetHeight > top) to = middle;
      else from = middle + 1;
    }
    setStep(Math.floor(from / STEP));
  }, [list]);
  // Rows that come or go, as in a search, leave others in view without a scroll.
  // biome-ignore lint/correctness/useExhaustiveDependencies: a new count is the reason to look
  useLayoutEffect(look, [look, count]);
  return { isNear: (index: number) => index >= (step - 1) * STEP && index < (step + 2) * STEP, look };
}

/**
 * The place of a worksheet in its list. A workbook can have thousands, so each is an empty row of the same height until it
 * comes near, and stays drawn from then on. The empty row takes part in dragging like any other.
 */
export const SheetPlace = memo(function SheetPlace({ near, ...props }: SheetItemProps & { near: boolean }) {
  const [drawn, setDrawn] = useState(near);
  if (near && !drawn) setDrawn(true);
  if (near || drawn) return <SheetItem {...props} />;
  return (
    <div
      className="kit-run__item kit-run__file"
      data-drag={props.draggable ? "" : undefined}
      data-sheet={keyOf({ run: props.run, workbook: props.workbook, worksheet: props.worksheet.name })}
    >
      <div className="kit-run__head" data-level={2} />
    </div>
  );
});
