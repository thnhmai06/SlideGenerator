import type { CSSProperties, PointerEvent } from "react";
import { classNames } from "@/components/ui/class-names";
import { SlideCanvas, type SlideShape } from "@/components/ui/slide-canvas";
import type { SlideSummary } from "@/daemon/contract";
import { formatCount } from "@/lib/format";
import { useWords } from "@/services/services";
import { shapeNames } from "./draft";

const known = new WeakMap<SlideSummary, SlideShape[]>();
/** The picture shapes of a slide as the canvas draws them, from back to front. */
export function framesOf(slide: SlideSummary): SlideShape[] {
  let frames = known.get(slide);
  if (!frames) {
    frames = slide.shapes.map(({ name, x, y, width, height }, index) => ({
      id: String(index),
      group: name,
      name,
      kind: "image" as const,
      x: x / slide.width,
      y: y / slide.height,
      w: width / slide.width,
      h: height / slide.height,
    }));
    known.set(slide, frames);
  }
  return frames;
}
export const slideRatio = ({ width, height }: SlideSummary) => `${width} / ${height}`;

const percent = (value: number) => `${value * 100}%`;
const boxOf = ({ x, y, w, h }: SlideShape) => ({
  left: percent(x),
  top: percent(y),
  width: percent(w),
  height: percent(h),
});

/** What the canvas and the list of shapes beside it share: the chosen name and the one under the pointer. */
export type ShapeMarks = {
  hot: string | null;
  setHot: (name: string | null) => void;
  over: string | null;
  setOver: (name: string | null) => void;
  /** The shapes with a rule. */
  ruled?: ReadonlySet<string>;
};

type StageProps = ShapeMarks & {
  slide: SlideSummary;
  picture?: string;
  label: string;
  className?: string;
  style?: CSSProperties;
};

/**
 * A slide whose picture shapes can be picked, each with its name. Where shapes overlap, each click on the same spot
 * goes one deeper, then none, then the top again. A keyboard activation names its shape itself.
 */
export function SlideStage({ slide, picture, label, className, style, hot, setHot, over, setOver, ruled }: StageProps) {
  const words = useWords().rules.shapes;
  const frames = framesOf(slide);
  /** The names under the pointer, topmost first. */
  const under = (event: PointerEvent<HTMLElement> | React.MouseEvent<HTMLElement>) => {
    const box = event.currentTarget.getBoundingClientRect();
    const x = (event.clientX - box.left) / box.width;
    const y = (event.clientY - box.top) / box.height;
    const hits = frames.filter((f) => x >= f.x && x <= f.x + f.w && y >= f.y && y <= f.y + f.h);
    return [...new Set(hits.reverse().map((f) => f.name))];
  };
  return (
    <div
      className={classNames("kit-slide", className)}
      style={{ "--slide-ratio": slideRatio(slide), ...style } as CSSProperties}
      title={over ?? undefined}
      onClickCapture={(event) => {
        if (!event.detail) return;
        const hits = under(event);
        if (!hits.length) return;
        event.stopPropagation();
        setHot(hits[hot === null ? 0 : hits.indexOf(hot) + 1] ?? null);
      }}
      onPointerMove={(event) => setOver(under(event)[0] ?? null)}
      onPointerLeave={() => setOver(null)}
    >
      <SlideCanvas
        shapes={frames}
        picture={picture}
        label={label}
        pick={{ selected: hot, label: words.pick, onPick: (name) => setHot(hot === name ? null : name) }}
      />
      {frames.map((f) => (
        <span
          key={f.id}
          className={classNames("kit-peek__name", hot === f.name && "is-hot", over === f.name && "is-over")}
          aria-hidden="true"
          style={
            {
              left: percent(f.x),
              top: percent(f.y),
              maxWidth: ruled?.has(f.name) ? `calc(${percent(f.w)} - 1.5em)` : percent(f.w),
              "--frame": Math.min(f.w, f.h),
            } as CSSProperties
          }
        >
          {f.name}
        </span>
      ))}
      {frames.map((f) =>
        ruled?.has(f.name) ? (
          <span key={f.id} className="kit-slide__ruled" aria-hidden="true" style={boxOf(f)} />
        ) : null,
      )}
      {frames.map((f) =>
        over === f.name ? <span key={f.id} className="kit-slide__over" aria-hidden="true" style={boxOf(f)} /> : null,
      )}
    </div>
  );
}

/** The picture shapes of a slide by name, one per line. A state sign stands before the name, where no ellipsis cuts it. */
export function ShapeList({
  slide,
  hot,
  setHot,
  over,
  setOver,
  ruled,
  bad,
}: ShapeMarks & { slide: SlideSummary; bad?: ReadonlySet<string> }) {
  const words = useWords().rules.shapes;
  const names = shapeNames(slide.shapes);
  return (
    <>
      <strong className="kit-sec">{words.title(formatCount(names.length))}</strong>
      {names.length ? (
        <div className="kit-chips">
          {names.map((name) => (
            <button
              key={name}
              type="button"
              title={name}
              className={classNames(
                "sg-chip",
                hot === name && "is-checked",
                bad?.has(name) && "is-invalid",
                over === name && "is-over",
                ruled?.has(name) && "is-ruled",
              )}
              data-issue={bad?.has(name) ? "warn" : undefined}
              aria-pressed={hot === name}
              onPointerEnter={() => setOver(name)}
              onPointerLeave={() => setOver(null)}
              onFocus={() => setOver(name)}
              onBlur={() => setOver(null)}
              onClick={() => setHot(hot === name ? null : name)}
            >
              {bad?.has(name) ? "! " : ruled?.has(name) ? <span className="sr-only">{words.ruled} </span> : null}
              {name}
            </button>
          ))}
        </div>
      ) : (
        <p className="small muted">{words.none}</p>
      )}
    </>
  );
}
