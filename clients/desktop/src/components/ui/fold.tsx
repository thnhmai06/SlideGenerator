import { type RefObject, useLayoutEffect, useRef, useState } from "react";
import { Disclosure, type DisclosureProps } from "./disclosure";
import { EASING, isStill } from "./motion";

/**
 * Keeps a body mounted until it has rolled up. The ref goes anywhere inside `host`, whose direct child `body` rolls.
 * `reveal`: the page follows the part that was just opened, to the top of the view.
 */
export function useRoll<E extends Element>(
  open: boolean,
  host: string,
  body: string,
  reveal = false,
): [shown: boolean, ref: RefObject<E | null>] {
  const [shown, setShown] = useState(open);
  const ref = useRef<E>(null);
  const was = useRef(open);
  if (open && !shown) setShown(true);
  useLayoutEffect(() => {
    if (was.current === open) return;
    was.current = open;
    const box = ref.current?.closest(host);
    const rolling = box?.querySelector<HTMLElement>(`:scope > ${body}`);
    const still = isStill();
    const end = () => {
      if (!open) setShown(false);
      else if (reveal) box?.scrollIntoView({ block: "start", behavior: still ? "auto" : "smooth" });
    };
    if (!rolling || still) {
      end();
      return;
    }
    const full = { height: `${rolling.offsetHeight}px`, overflow: "hidden" };
    const none = { height: "0px", paddingTop: 0, paddingBottom: 0, opacity: 0, overflow: "hidden" };
    const roll = rolling.animate(open ? [none, full] : [full, none], {
      duration: 220,
      easing: EASING,
      fill: open ? "none" : "forwards",
    });
    roll.onfinish = end;
    return () => roll.cancel();
  }, [open, host, body, reveal]);
  return [shown, ref];
}

export type FoldProps = DisclosureProps & { reveal?: boolean };

/** A `Disclosure` that rolls open and shut. */
export function Fold({ open = false, title, className, reveal, ...rest }: FoldProps) {
  const [shown, ref] = useRoll<HTMLSpanElement>(open, ".sg-disc", ".sg-disc__body", reveal);
  const closing = shown && !open ? "is-closing" : "";
  return (
    <Disclosure
      {...rest}
      open={shown}
      className={[className, closing].filter(Boolean).join(" ")}
      title={<span ref={ref}>{title}</span>}
    />
  );
}
