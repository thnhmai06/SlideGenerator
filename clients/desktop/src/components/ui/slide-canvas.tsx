import { type ComponentProps, useState } from "react";
import { classNames } from "@/components/ui/class-names";
import { ShapeOverlay } from "@/components/ui/shape-overlay";

/** A shape of a slide, placed in 0..1 coordinates. */
export type SlideShape = {
  id: string;
  name: string;
  kind: "text" | "image";
  x: number;
  y: number;
  w: number;
  h: number;
  /** Shapes of one group are picked together, under this id. */
  group?: string;
};

export type SlidePick = {
  selected: string | null;
  /** The accessible name of the button over a picture shape. */
  label: (name: string) => string;
  onPick: (id: string) => void;
};

export type SlideCanvasProps = Omit<ComponentProps<"div">, "children"> & {
  shapes: SlideShape[];
  label: string;
  mini?: boolean;
  /** The picture of the slide, under the shapes. */
  picture?: string;
  /** Makes each picture shape a button. */
  pick?: SlidePick;
};

const place = ({ x, y, w, h }: SlideShape) => ({
  left: `${x * 100}%`,
  top: `${y * 100}%`,
  width: `${w * 100}%`,
  height: `${h * 100}%`,
});

/** A drawn stand-in for a slide: text shapes as rules, picture shapes as crossed frames. */
export function SlideCanvas({ shapes, label, mini = false, pick, picture, className, ...rest }: SlideCanvasProps) {
  // The stand-in stays until a picture can be seen, and that one stays until the next can.
  const [pictured, setPictured] = useState(false);
  if (pictured && !picture) setPictured(false);
  return (
    // An image may not hold buttons, so a canvas that is picked from is a group.
    // biome-ignore lint/a11y/useAriaPropsSupportedByRole: both roles take a name.
    <div
      className={classNames("sg-canvas", mini && "sg-canvas--mini", pictured && "sg-canvas--pictured", className)}
      role={pick ? "group" : "img"}
      aria-label={label}
      {...rest}
    >
      {picture ? (
        <img
          className="sg-canvas__picture"
          src={picture}
          alt=""
          draggable={false}
          decoding="async"
          onLoad={() => setPictured(true)}
        />
      ) : null}
      {shapes.map((shape) => (
        <div
          key={shape.id}
          className={classNames("sg-canvas__shape", `sg-canvas__shape--${shape.kind}`)}
          style={place(shape)}
        >
          {shape.kind === "text" && !pictured ? <i /> : null}
        </div>
      ))}
      {pick
        ? shapes
            .filter((shape) => shape.kind === "image")
            .map((shape) => {
              const key = shape.group ?? shape.id;
              const selected = key === pick.selected;
              return (
                <button
                  key={shape.id}
                  type="button"
                  aria-label={pick.label(shape.name)}
                  aria-pressed={selected}
                  className="sg-canvas__pick"
                  style={place(shape)}
                  onClick={() => pick.onPick(key)}
                >
                  <ShapeOverlay
                    state={selected ? "assigned" : "unassigned"}
                    style={{
                      position: "absolute",
                      inset: 0,
                      background: selected ? "color-mix(in oklch,var(--accent) 18%,transparent)" : undefined,
                    }}
                  />
                </button>
              );
            })
        : null}
    </div>
  );
}
