import { type ReactNode, useEffect, useRef, useState } from "react";
import zebra from "@/assets/netvips-zebra.jpg";
import { classNames } from "@/components/ui/class-names";
import { Dropdown } from "@/components/ui/dropdown";
import { useRoll } from "@/components/ui/fold";
import { Icon } from "@/components/ui/icon";
import { IconButton } from "@/components/ui/icon-button";
import { Tip } from "@/components/ui/tip";
import { movedIndex, moveItem, useDragOrder } from "@/components/ui/use-drag-order";
import type { AnchorType, Crop, InterestType, Point } from "@/daemon/contract";
import { formatPercent } from "@/lib/format";
import { useServices, useWords } from "@/services/services";
import { homePivot, retarget } from "./crops";
import { NEW_CROP } from "./draft";

type Anchor = Extract<Crop, { type: "Anchor" }>;
type Marked = Exclude<AnchorType, "Image">;

const REGIONS: InterestType[] = ["Attention", "Entropy", "Low", "High", "All"];
/**
 * Where each anchor is drawn on the schematic face, in its 100×120 box. Left and right are the person's own, as in the
 * face detector: the right eye is on the left of the picture.
 */
const MARKS: Record<Marked, [number, number]> = {
  Face: [50, 66],
  LeftEye: [66, 60],
  Eyes: [50, 60],
  RightEye: [34, 60],
  Nose: [50, 80],
  LeftMouth: [62, 94],
  Mouth: [50, 94],
  RightMouth: [38, 94],
};
const MARK_NAMES = Object.keys(MARKS) as Marked[];

const round = (value: number) => Math.round(value * 100) / 100;
const within = (value: number) => Math.min(1, Math.max(0, value));
const percent = (value: number) => `${Math.round(value * 100)}%`;
const isEnter = (key: string) => key === "Enter" || key === " ";

// #region Drawings

/** The schematic face. With `onPick` its dots choose the anchor. */
function FaceArt({ type, onPick }: { type: Marked; onPick?: (mark: Marked) => void }) {
  const names = useWords().rules.crop.marks;
  const pick = (mark: Marked) => ({
    role: "button",
    tabIndex: 0,
    "aria-label": names[mark],
    "aria-pressed": type === mark,
    onClick: () => onPick?.(mark),
    onKeyDown: (event: React.KeyboardEvent) => {
      if (!isEnter(event.key)) return;
      event.preventDefault();
      onPick?.(mark);
    },
  });
  return (
    <>
      {/* The whole head is the "whole face" mark: it is tinted, not dotted. */}
      <ellipse
        className={classNames("kit-face__head", type === "Face" && "is-on")}
        cx="50"
        cy="60"
        rx="40"
        ry="55"
        {...(onPick ? { ...pick("Face"), "data-pick": "" } : null)}
      >
        {onPick ? <title>{names.Face}</title> : null}
      </ellipse>
      <path
        className="kit-face__line"
        d="M26 60q8-6 16 0q-8 6-16 0M58 60q8-6 16 0q-8 6-16 0M25 52q9-5 18-1M57 51q9-4 18 1M47 63l-3 16q-3 5 3 4q3 3 6 0q6 1 3-4M38 94q6-5 12-2q6-3 12 2q-12 11-24 0M38 94q12 3 24 0"
      />
      {onPick
        ? MARK_NAMES.filter((mark) => mark !== "Face").map((mark) => (
            // A small dot with a wider invisible target, so it stays easy to hit.
            <g key={mark} className={classNames("kit-face__mark", mark === type && "is-on")} {...pick(mark)}>
              <title>{names[mark]}</title>
              <circle className="kit-face__hit" cx={MARKS[mark][0]} cy={MARKS[mark][1]} r="6.5" />
              <circle className="kit-face__dot" cx={MARKS[mark][0]} cy={MARKS[mark][1]} r={mark === type ? 4.2 : 3} />
            </g>
          ))
        : null}
    </>
  );
}

/** A stand-in photograph, square. */
const PictureArt = () => (
  <>
    <rect className="kit-face__head" width="100" height="100" />
    <path className="kit-face__line" d="M0 84l28-34 20 24 14-13 38 36M72 22a7 7 0 1 0 .1 0" />
  </>
);

const SNAPS = [0, 1 / 3, 0.5, 2 / 3, 1];
const STEPS: Record<string, [number, number]> = {
  ArrowLeft: [-0.01, 0],
  ArrowRight: [0.01, 0],
  ArrowUp: [0, -0.01],
  ArrowDown: [0, 0.01],
};

/**
 * A framed area with one point in it: drag or arrow keys move the point, which snaps to the thirds and the middle. The
 * two lines through it cut the frame into four parts, each with its share of the area.
 */
function PointFrame({
  size: [w, h],
  at: { x, y },
  onMove,
  label,
  children,
}: {
  size: [number, number];
  at: Point;
  onMove: (point: Point) => void;
  label: string;
  children: ReactNode;
}) {
  const words = useWords().rules.crop;
  const snap = (value: number) => round(within(SNAPS.find((line) => Math.abs(line - value) < 0.03) ?? value));
  const point = (event: React.PointerEvent) => {
    const box = event.currentTarget.getBoundingClientRect();
    onMove({ x: snap((event.clientX - box.left) / box.width), y: snap((event.clientY - box.top) / box.height) });
  };
  const cells = [
    [0, 0, x, y],
    [x, 0, 1 - x, y],
    [0, y, x, 1 - y],
    [x, y, 1 - x, 1 - y],
  ];
  return (
    <div className="kit-frame">
      <div className="kit-frame__top" style={{ width: w }}>
        <span style={{ width: percent(x) }}>{formatPercent(x)}</span>
        <span style={{ width: percent(1 - x) }}>{formatPercent(1 - x)}</span>
      </div>
      <div className="kit-frame__left" style={{ height: h }}>
        <span style={{ height: percent(y) }}>{formatPercent(y)}</span>
        <span style={{ height: percent(1 - y) }}>{formatPercent(1 - y)}</span>
      </div>
      <div
        className="kit-frame__box"
        style={{ width: w, height: h }}
        // biome-ignore lint/a11y/noNoninteractiveTabindex: the arrow keys move the point
        tabIndex={0}
        role="application"
        aria-label={words.point(label, formatPercent(x), formatPercent(y))}
        onKeyDown={(event) => {
          const step = STEPS[event.key];
          if (!step) return;
          event.preventDefault();
          onMove({ x: round(within(x + step[0])), y: round(within(y + step[1])) });
        }}
        onPointerDown={(event) => {
          event.currentTarget.setPointerCapture(event.pointerId);
          point(event);
        }}
        onPointerMove={(event) => {
          if (event.buttons & 1) point(event);
        }}
      >
        <svg width={w} height={h} aria-hidden="true">
          {children}
        </svg>
        {[1 / 3, 0.5, 2 / 3].map((line) => (
          <span
            key={line}
            className={classNames("kit-frame__gv", line === 0.5 && "is-mid")}
            style={{ left: `${line * 100}%` }}
          />
        ))}
        {[1 / 3, 0.5, 2 / 3].map((line) => (
          <span
            key={line}
            className={classNames("kit-frame__gh", line === 0.5 && "is-mid")}
            style={{ top: `${line * 100}%` }}
          />
        ))}
        {cells.map(([left, top, width, height], index) =>
          width * height >= 0.05 ? (
            <span
              // biome-ignore lint/suspicious/noArrayIndexKey: the four corners
              key={index}
              className={`kit-frame__cell is-${index}`}
              style={{ left: percent(left), top: percent(top), width: percent(width), height: percent(height) }}
            >
              <span>{formatPercent(width * height)}</span>
            </span>
          ) : null,
        )}
        <span className="kit-frame__v" style={{ left: percent(x) }} />
        <span className="kit-frame__h" style={{ top: percent(y) }} />
        <span className="kit-frame__dot" style={{ left: percent(x), top: percent(y) }} />
      </div>
    </div>
  );
}

/** Both frames have the shape's proportions: the preview takes the picture to be exactly as big as the shape. */
const frameSize = (ratio: number): [number, number] => {
  const width = Math.min(270, 210 * ratio);
  return [width, width / ratio];
};

/** The crop in the shape's proportions. The picture is laid so its anchor sits on the pivot. */
function CropFrame({ crop, ratio, onMove }: { crop: Anchor; ratio: number; onMove: (pivot: Point) => void }) {
  const words = useWords().rules.crop;
  const [w, h] = frameSize(ratio);
  const { anchorType: type, anchorRatio: shift, pivot } = crop;
  // A face small enough to stay whole with any mark in the middle; a photograph is stretched over its box.
  const face = Math.min(w / 2 / 58, h / 2 / 90);
  const [sx, sy] = type === "Image" ? [w / 100, h / 100] : [face, face];
  // What a shift of 1 is, as in the daemon: the eye distance, the mouth width, or else the face's size.
  const unit = /Eye/.test(type) ? [32, 32] : /Mouth/.test(type) ? [24, 24] : [80, 95];
  const [ax, ay] =
    type === "Image"
      ? [(0.5 + shift.x) * 100, (0.5 + shift.y) * 100]
      : [MARKS[type][0] + shift.x * unit[0], MARKS[type][1] + shift.y * unit[1]];
  return (
    <PointFrame size={[w, h]} at={pivot} label={words.pivotFrame} onMove={onMove}>
      <g transform={`translate(${pivot.x * w - ax * sx} ${pivot.y * h - ay * sy}) scale(${sx} ${sy})`}>
        {type === "Image" ? <PictureArt /> : <FaceArt type={type} />}
      </g>
    </PointFrame>
  );
}

/** The picture to anchor on, framed like the crop: the point is the anchor, as a share of the picture. */
function AnchorFrame({ crop, ratio, onMove }: { crop: Anchor; ratio: number; onMove: (shift: Point) => void }) {
  const words = useWords().rules.crop;
  const [w, h] = frameSize(ratio);
  const { x, y } = crop.anchorRatio;
  return (
    <PointFrame
      size={[w, h]}
      at={{ x: within(0.5 + x), y: within(0.5 + y) }}
      label={words.anchorFrame}
      onMove={(point) => onMove({ x: round(point.x - 0.5), y: round(point.y - 0.5) })}
    >
      <g transform={`scale(${w / 100} ${h / 100})`}>
        <PictureArt />
      </g>
    </PointFrame>
  );
}

// The smartcrop of the libvips the app ships. Move the tag and the lines when NetVips.Native moves,
// here and in pictures.md of the user guide.
const SMARTCROP = "https://github.com/libvips/libvips/blob/v8.18.8/libvips/conversion/smartcrop.c#";
const REGION_LINES: Record<InterestType, string> = {
  Attention: "L202-L318",
  Entropy: "L104-L174",
  Low: "L358-L362",
  High: "L381-L384",
  All: "L386-L391",
};
/*
 * Where the window landed along the free axis (0..1) when the daemon's libvips cropped the sample picture, per shape
 * ratio: ratio, Attention, Entropy, Low, High.
 */
const REGION_AT = [
  [0.25, 0.8, 0.51, 0, 1],
  [0.4, 0.84, 0.75, 0, 1],
  [0.5, 0.82, 0.62, 0, 1],
  [0.65, 0.88, 0.74, 0, 1],
  [0.8, 0.96, 0.74, 0, 1],
  [1, 1, 0.61, 0, 1],
  [1.2, 1, 0.33, 0, 1],
  [1.35, 1, 0, 0, 1],
  [1.5, 0, 0, 0, 0],
  [1.8, 0.68, 1, 0, 1],
  [2.2, 0.49, 0.87, 0, 1],
  [3, 0.5, 0.62, 0, 1],
];

/** The kept window has the shape's proportions; the rest of the picture is dimmed. */
function RegionArt({ type, ratio }: { type: InterestType; ratio: number }) {
  const { shell } = useServices();
  const words = useWords().rules.crop;
  const text = words.help[type];
  const whole = type === "All";
  const off = (row: number[]) => Math.abs(Math.log(row[0] / ratio));
  const near = REGION_AT.reduce((best, row) => (off(row) < off(best) ? row : best));
  const at = whole ? 0 : near[REGIONS.indexOf(type) + 1];
  const w = whole ? 300 : Math.min(300, 200 * ratio);
  const h = whole ? 200 : Math.min(200, 300 / ratio);
  const x = (300 - w) * at;
  const y = (200 - h) * at;
  return (
    <div className="kit-region">
      <svg viewBox="0 0 300 200" width="300" height="200" role="img" aria-label={words.illustration(text)}>
        <image href={zebra} width="300" height="200" />
        <path className="kit-region__dim" fillRule="evenodd" d={`M0 0h300v200H0zM${x} ${y}v${h}h${w}v${-h}z`} />
        <rect className="kit-region__window" x={x + 1} y={y + 1} width={w - 2} height={h - 2} />
      </svg>
      <p className="small muted">
        {text}{" "}
        <a
          className="kit-doclink"
          href={SMARTCROP + REGION_LINES[type]}
          onClick={(event) => {
            event.preventDefault();
            void shell.openPage(event.currentTarget.href);
          }}
        >
          {words.details}
        </a>
        .
      </p>
    </div>
  );
}

// #endregion

// #region One crop

function NumberBox({
  label,
  name,
  value,
  onChange,
  min,
  max,
}: {
  label: string;
  /** The accessible name, which says what the number is of. */
  name: string;
  value: number;
  onChange: (value: number) => void;
  min?: number;
  max?: number;
}) {
  const input = useRef<HTMLInputElement>(null);
  // What is being typed stays as typed ("-" and an empty box are not numbers yet).
  const [text, setText] = useState<string | null>(null);
  const limit = (next: number) => Math.min(max ?? Number.POSITIVE_INFINITY, Math.max(min ?? -Infinity, next));
  const latest = useRef({ value, onChange, limit });
  latest.current = { value, onChange, limit };
  // React's wheel listener is passive: it cannot stop the page.
  useEffect(() => {
    const element = input.current;
    if (!element) return;
    const wheel = (event: WheelEvent) => {
      if (!event.deltaY) return;
      event.preventDefault();
      setText(null);
      const now = latest.current;
      now.onChange(now.limit(round(now.value + (event.deltaY < 0 ? 0.05 : -0.05))));
    };
    element.addEventListener("wheel", wheel, { passive: false });
    return () => element.removeEventListener("wheel", wheel);
  }, []);
  return (
    <label className="kit-nb">
      <span>{label}</span>
      <input
        ref={input}
        className="kit-num"
        type="number"
        aria-label={name}
        step={0.05}
        min={min}
        max={max}
        value={text ?? value}
        onChange={(event) => {
          const typed = event.target.value;
          setText(typed);
          if (typed !== "") onChange(limit(Number(typed)));
        }}
        onBlur={() => setText(null)}
      />
    </label>
  );
}

function cropName(words: ReturnType<typeof useWords>["rules"]["crop"], crop: Crop): string {
  if (crop.type === "Interest") return words.regionName(crop.interestType);
  const type = crop.anchorType;
  return words.anchorName(type === "Image" ? words.image : words.faceName(words.marks[type]));
}

const unitOf = (type: AnchorType) =>
  type === "Image" ? "image" : /Eye/.test(type) ? "eyes" : /Mouth/.test(type) ? "mouth" : "face";

const WIDE = { gridColumn: "2 / -1" };

/** What one crop follows, its numbers and what it looks like. */
function CropBody({ crop, ratio, onChange }: { crop: Crop; ratio: number; onChange: (crop: Crop) => void }) {
  const words = useWords().rules.crop;
  const anchor = (target: AnchorType) => onChange(retarget(crop, "Anchor", target));
  const region = (target: InterestType) => onChange(retarget(crop, "Interest", target));
  const row = (label: string, value: string, options: { value: string; label: string }[], set: (v: string) => void) => (
    <>
      <span className="small muted">{label}</span>
      <Dropdown label={label} placeholder={label} value={value} options={options} onChange={set} style={WIDE} />
    </>
  );
  return (
    <div className="kit-roi__body">
      <div className="kit-roi__nums">
        {row(
          words.kind,
          crop.type,
          [
            { value: "Anchor", label: words.addKinds.anchor },
            { value: "Interest", label: words.addKinds.region },
          ],
          (kind) => (kind === "Anchor" ? anchor("Face") : region("Attention")),
        )}
        {crop.type === "Interest" ? (
          row(
            words.region,
            crop.interestType,
            REGIONS.map((value) => ({ value, label: value })),
            (value) => region(value as InterestType),
          )
        ) : (
          <>
            {row(
              words.follows,
              crop.anchorType === "Image" ? "Image" : "Face",
              [
                { value: "Face", label: words.face },
                { value: "Image", label: words.image },
              ],
              (value) => anchor(value as AnchorType),
            )}
            {crop.anchorType !== "Image"
              ? row(
                  words.part,
                  crop.anchorType,
                  MARK_NAMES.map((value) => ({ value, label: words.marks[value] })),
                  (value) => anchor(value as AnchorType),
                )
              : null}
            <span className="small muted">
              <span className="kit-nowrap">
                {words.anchor}
                <Tip text={words.anchorTip(crop.anchorType === "Image" ? "image" : "face", unitOf(crop.anchorType))} />
              </span>
            </span>
            <NumberBox
              label="x"
              name={words.anchorX}
              value={crop.anchorRatio.x}
              onChange={(x) => onChange({ ...crop, anchorRatio: { ...crop.anchorRatio, x } })}
            />
            <NumberBox
              label="y"
              name={words.anchorY}
              value={crop.anchorRatio.y}
              onChange={(y) => onChange({ ...crop, anchorRatio: { ...crop.anchorRatio, y } })}
            />
            <IconButton
              size={28}
              label={words.resetAnchor}
              disabled={!crop.anchorRatio.x && !crop.anchorRatio.y}
              onClick={() => onChange({ ...crop, anchorRatio: { x: 0, y: 0 } })}
            >
              <Icon name="arrow-reset" size={14} />
            </IconButton>
            <span className="small muted">
              <span className="kit-nowrap">
                {words.pivot}
                <Tip text={words.pivotTip} />
              </span>
            </span>
            <NumberBox
              label="x"
              name={words.pivotX}
              value={crop.pivot.x}
              min={0}
              max={1}
              onChange={(x) => onChange({ ...crop, pivot: { ...crop.pivot, x } })}
            />
            <NumberBox
              label="y"
              name={words.pivotY}
              value={crop.pivot.y}
              min={0}
              max={1}
              onChange={(y) => onChange({ ...crop, pivot: { ...crop.pivot, y } })}
            />
            <IconButton
              size={28}
              label={words.resetPivot}
              disabled={crop.pivot.x === 0.5 && crop.pivot.y === homePivot(crop.anchorType).y}
              onClick={() => onChange({ ...crop, pivot: homePivot(crop.anchorType) })}
            >
              <Icon name="arrow-reset" size={14} />
            </IconButton>
          </>
        )}
      </div>
      {crop.type === "Interest" ? (
        <div className="kit-roi__views">
          <RegionArt type={crop.interestType} ratio={ratio} />
        </div>
      ) : (
        <div className="kit-roi__views">
          {crop.anchorType === "Image" ? (
            <AnchorFrame crop={crop} ratio={ratio} onMove={(anchorRatio) => onChange({ ...crop, anchorRatio })} />
          ) : (
            // biome-ignore lint/a11y/useSemanticElements: an svg cannot be a fieldset
            <svg
              className="kit-face"
              viewBox="0 0 100 120"
              width="180"
              height="216"
              role="group"
              aria-label={words.part}
            >
              <FaceArt
                type={crop.anchorType}
                onPick={(anchorType) => onChange({ ...crop, anchorType, anchorRatio: { x: 0, y: 0 } })}
              />
            </svg>
          )}
          <CropFrame crop={crop} ratio={ratio} onMove={(pivot) => onChange({ ...crop, pivot })} />
        </div>
      )}
    </div>
  );
}

function CropRow({
  crop,
  ratio,
  index,
  count,
  open,
  dragged,
  onGrab,
  onToggle,
  onChange,
  onStep,
  onRemove,
}: {
  crop: Crop;
  ratio: number;
  index: number;
  count: number;
  open: boolean;
  dragged: boolean;
  onGrab: (event: React.PointerEvent) => void;
  onToggle: () => void;
  onChange: (crop: Crop) => void;
  onStep: (step: 1 | -1) => void;
  onRemove: () => void;
}) {
  const words = useWords().rules.crop;
  const [shown, ref] = useRoll<HTMLDivElement>(open, ".kit-roi", ".kit-roi__body");
  return (
    <div ref={ref} className={classNames("kit-roi", dragged && "is-dragging")} data-crop="">
      <div className="kit-roi__top" data-rankrow="" onPointerDown={onGrab}>
        <span className="kit-grip" aria-hidden="true">
          <Icon name="drag" size={16} />
        </span>
        <button
          type="button"
          className="kit-roi__toggle"
          aria-expanded={open}
          title={words.dragTip}
          onClick={onToggle}
          onKeyDown={(event) => {
            const step = event.key === "ArrowUp" ? -1 : event.key === "ArrowDown" ? 1 : 0;
            if (!step || !event.altKey || index + step < 0 || index + step >= count) return;
            event.preventDefault();
            onStep(step);
          }}
        >
          <span className="kit-rank">
            <span className="kit-rank__n" data-rank="">
              {index + 1}
            </span>
            <span className="kit-rank__arrow">
              <Icon name="chevron-right" size={16} />
            </span>
          </span>
          <span className="kit-roi__name">{cropName(words, crop)}</span>
        </button>
        <IconButton size={28} label={words.remove} disabled={count === 1} onClick={onRemove}>
          <Icon name="dismiss" size={14} />
        </IconButton>
      </div>
      {shown ? <CropBody crop={crop} ratio={ratio} onChange={onChange} /> : null}
    </div>
  );
}

// #endregion

/** The crops of a picture, tried from the top: opened, reordered, added and removed. */
export function CropList({
  crops,
  ratio,
  onChange,
}: {
  crops: Crop[];
  /** The width of the shape over its height. */
  ratio: number;
  /** Applied to the crops as last asked for. */
  onChange: (edit: (crops: Crop[]) => Crop[]) => void;
}) {
  const words = useWords().rules.crop;
  const [open, setOpen] = useState<number[]>([]);
  const list = useRef<HTMLDivElement>(null);
  const move = (from: number, to: number) => {
    onChange((now) => moveItem(now, from, to));
    setOpen((now) => now.map((index) => movedIndex(index, from, to)));
  };
  const { dragged, grab } = useDragOrder({ item: "[data-crop]", onMove: move });
  const focus = (index: number) =>
    setTimeout(() => list.current?.querySelectorAll<HTMLElement>(".kit-roi__toggle")[index]?.focus());
  return (
    <div className="kit-roilist" data-draglist="" ref={list}>
      {crops.map((crop, index) => (
        <CropRow
          // biome-ignore lint/suspicious/noArrayIndexKey: a crop is its place in the order, and two may be equal
          key={index}
          crop={crop}
          ratio={ratio}
          index={index}
          count={crops.length}
          open={open.includes(index)}
          dragged={dragged === index}
          onGrab={grab(index)}
          onToggle={() =>
            setOpen((now) => (now.includes(index) ? now.filter((other) => other !== index) : [...now, index]))
          }
          onChange={(next) => onChange((now) => now.map((other, at) => (at === index ? next : other)))}
          onStep={(step) => {
            move(index, index + step);
            focus(index + step);
          }}
          onRemove={() => {
            onChange((now) => now.filter((_, at) => at !== index));
            setOpen((now) =>
              now.filter((other) => other !== index).map((other) => (other > index ? other - 1 : other)),
            );
            focus(Math.min(index, crops.length - 2));
          }}
        />
      ))}
      <Dropdown
        value=""
        label={words.add}
        placeholder={words.add}
        options={[
          { value: "anchor", label: words.addKinds.anchor },
          { value: "region", label: words.addKinds.region },
        ]}
        onChange={(kind) => {
          setOpen((now) => [...now, crops.length]);
          onChange((now) => [...now, NEW_CROP[kind as keyof typeof NEW_CROP]]);
        }}
        style={{ width: 200 }}
      />
    </div>
  );
}
