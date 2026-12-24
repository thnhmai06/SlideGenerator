import { type ComponentProps, type CSSProperties, type KeyboardEvent, useRef } from "react";
import appLogo from "@/assets/brand/app-logo.png";
import appName from "@/assets/brand/app-name.png";
import { classNames } from "@/components/ui/class-names";

// The frame is the lockup canvas of app-logo.png (1792x848). The easing comes from the Figma prototype.
const FRAME_W = 1792;
const FRAME_H = 848;
const DURATION = 500;
const EASING = "cubic-bezier(0.15, 0.70, 0.10, 1.00)";
// translateX of each layer at reveal progress t (0 = start, 1 = finish), as in the keyframes of logo-animation.css.
const TRAVEL = { icon: 407, clip: 1142, word: 2120 };
const LAYERS: [string, (t: number) => number][] = [
  [".sg-brandreveal__icon", (t) => TRAVEL.icon * (1 - t)],
  [".sg-brandreveal__mask", (t) => TRAVEL.clip * (1 - t)],
  [".sg-brandreveal__wordmark", (t) => -TRAVEL.clip + TRAVEL.word * t],
];

export type LogoAnimationProps = Omit<ComponentProps<"div">, "children" | "ref"> & {
  alt: string;
  width?: number;
  delay?: number;
  interactive?: boolean;
};

/** The logo lockup that reveals itself; when interactive, a click folds it back to the mark and out again. */
export function LogoAnimation({
  alt,
  width = 1344,
  delay = 1000,
  interactive = false,
  className,
  style,
  ...rest
}: LogoAnimationProps) {
  const rootRef = useRef<HTMLDivElement>(null);
  const targetRef = useRef(1); // where the reveal is heading: 1 = full lockup, 0 = mark only

  // A click turns the reveal around from the point it has reached and runs the same easing towards the other end,
  // over the share of the duration that the remaining distance takes.
  const toggle = () => {
    const root = rootRef.current;
    const icon = root?.querySelector(".sg-brandreveal__icon");
    if (!root || !icon) return;
    const progress = 1 - new DOMMatrix(getComputedStyle(icon).transform).m41 / TRAVEL.icon; // read before cancelling
    const to = targetRef.current === 1 ? 0 : 1;
    targetRef.current = to;
    const reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const timing: KeyframeAnimationOptions = {
      duration: reduce ? 0 : DURATION * Math.abs(to - progress),
      easing: EASING,
      fill: "forwards",
    };
    for (const animation of root.getAnimations({ subtree: true })) animation.cancel();
    for (const [selector, at] of LAYERS) {
      root
        .querySelector(selector)
        ?.animate([{ transform: `translateX(${at(progress)}px)` }, { transform: `translateX(${at(to)}px)` }], timing);
    }
  };

  const interaction: ComponentProps<"div"> = interactive
    ? {
        role: "button",
        tabIndex: 0,
        "aria-label": alt,
        onClick: toggle,
        onKeyDown: (event: KeyboardEvent) => {
          if (event.key === "Enter" || event.key === " ") {
            event.preventDefault();
            toggle();
          }
        },
      }
    : {};

  return (
    <div
      ref={rootRef}
      className={classNames(
        "sg-brandreveal",
        "sg-brandreveal--play",
        interactive && "sg-brandreveal--interactive",
        className,
      )}
      style={
        {
          width,
          height: (width * FRAME_H) / FRAME_W,
          "--sg-reveal-delay": `${delay}ms`,
          "--sg-reveal-duration": `${DURATION}ms`,
          "--sg-reveal-ease": EASING,
          ...style,
        } as CSSProperties
      }
      {...interaction}
      {...rest}
    >
      <div className="sg-brandreveal__stage" style={{ transform: `scale(${width / FRAME_W})` }}>
        <div className="sg-brandreveal__mask">
          <img className="sg-brandreveal__wordmark" src={appName} alt="" />
        </div>
        <img className="sg-brandreveal__icon" src={appLogo} alt={interactive ? "" : alt} />
      </div>
    </div>
  );
}
