import { type ComponentProps, type ReactNode, useMemo, useState } from "react";
import { classNames } from "@/components/ui/class-names";

const OVERSCAN = 4;

export type VirtualListProps = Omit<ComponentProps<"div">, "children"> & {
  count: number;
  height?: number;
  /** Lets one row be taller, such as an expanded one. */
  itemHeight: (index: number) => number;
  renderItem: (index: number) => ReactNode;
};

/** A fixed-height viewport over a long list: only the rows near the scroll position exist in the DOM. */
export function VirtualList({
  count,
  height = 280,
  itemHeight,
  renderItem,
  className,
  onScroll,
  ...rest
}: VirtualListProps) {
  const [top, setTop] = useState(0);
  const offsets = useMemo(() => {
    const sums = [0];
    for (let index = 0, sum = 0; index < count; index++) {
      sum += itemHeight(index);
      sums.push(sum);
    }
    return sums;
  }, [count, itemHeight]);
  const offset = (index: number) => offsets[index] ?? 0;

  let first = 0;
  while (first < count && offset(first + 1) < top) first++;
  let last = first;
  while (last < count && offset(last) < top + height) last++;
  first = Math.max(0, first - OVERSCAN);
  last = Math.min(count, last + OVERSCAN);

  return (
    // biome-ignore lint/a11y/useSemanticElements: the rows are positioned boxes, not list items of a ul.
    <div
      className={classNames("sg-vlist", className)}
      style={{ height }}
      onScroll={(event) => {
        setTop(event.currentTarget.scrollTop);
        onScroll?.(event);
      }}
      // biome-ignore lint/a11y/noNoninteractiveTabindex: a scrolling region must be reachable by keyboard.
      tabIndex={0}
      role="list"
      {...rest}
    >
      <div style={{ position: "relative", height: offset(count) }}>
        {Array.from({ length: Math.max(0, last - first) }, (_, step) => {
          const index = first + step;
          return (
            // biome-ignore lint/a11y/useSemanticElements: see the list above.
            <div
              key={index}
              role="listitem"
              className="sg-vlist__item"
              style={{ position: "absolute", top: offset(index), left: 0, right: 0, height: itemHeight(index) }}
            >
              {renderItem(index)}
            </div>
          );
        })}
      </div>
    </div>
  );
}
