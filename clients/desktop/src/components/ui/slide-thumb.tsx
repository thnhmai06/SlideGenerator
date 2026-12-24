import type { ComponentProps } from "react";
import { classNames } from "@/components/ui/class-names";
import { SlideCanvas, type SlideShape } from "@/components/ui/slide-canvas";

export type SlideThumbProps = Omit<ComponentProps<"button">, "children" | "onSelect"> & {
  index: number;
  /** The accessible name of the drawing, such as the slide and its number. */
  label: string;
  shapes: SlideShape[];
  picture?: string;
  selected?: boolean;
  onSelect?: () => void;
};

/** One slide of the template picker: its drawing and its number. */
export function SlideThumb({ index, label, shapes, picture, selected, onSelect, className, ...rest }: SlideThumbProps) {
  return (
    <button
      type="button"
      aria-pressed={selected}
      className={classNames("sg-thumb", selected && "is-selected", className)}
      onClick={onSelect}
      {...rest}
    >
      <SlideCanvas mini shapes={shapes} label={label} picture={picture} />
      <span className="sg-thumb__n">{index}</span>
    </button>
  );
}
