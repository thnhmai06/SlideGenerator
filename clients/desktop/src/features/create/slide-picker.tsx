import { type ComponentProps, memo, useCallback, useEffect, useLayoutEffect, useRef, useState } from "react";
import { AtRoot } from "@/components/ui/at-root";
import { Button } from "@/components/ui/button";
import { Dialog } from "@/components/ui/dialog";
import { Icon } from "@/components/ui/icon";
import type { SlideShape } from "@/components/ui/slide-canvas";
import { SlideThumb } from "@/components/ui/slide-thumb";
import type { SlideSummary } from "@/daemon/contract";
import { formatCount, formatNumber } from "@/lib/format";
import { stem } from "@/lib/paths";
import { useServices, useWords } from "@/services/services";
import { type Deck, useInView, useSlidePreview } from "./slide-previews";
import { framesOf, ShapeList, SlideStage, slideRatio } from "./slide-stage";

/** A number input takes e, signs and separators unless they are refused before they land. */
export const WHOLE_ONLY: ComponentProps<"input"> = {
  inputMode: "numeric",
  step: 1,
  onBeforeInput: (event) => {
    const { data } = event.nativeEvent as InputEvent;
    if (data && /\D/.test(data)) event.preventDefault();
  },
  onPaste: (event) => {
    if (/\D/.test(event.clipboardData.getData("text"))) event.preventDefault();
  },
};
const percentText = new Intl.NumberFormat(undefined, { style: "percent" });
export const formatPercent = (value: number) => percentText.format(value);

const inRange = (text: string, total: number) => {
  const number = Number(text);
  return Number.isInteger(number) && number >= 1 && number <= total ? number : null;
};

const NONE: SlideShape[] = [];

type ThumbProps = {
  path: string;
  modified: number | null;
  slide: SlideSummary;
  index: number;
  selected: boolean;
  onSelect: (slide: number) => void;
};
/** Draws, and asks for, its slide only while it is in view. */
const Thumb = memo(function Thumb({ path, modified, slide, index, selected, onSelect }: ThumbProps) {
  const words = useWords().rules.template;
  const ref = useRef<HTMLButtonElement>(null);
  const seen = useInView(ref);
  const [picture] = useSlidePreview({ path, modified }, index, seen);
  return (
    <SlideThumb
      ref={ref}
      index={index}
      label={words.slide(index)}
      shapes={seen ? framesOf(slide) : NONE}
      picture={seen ? picture : undefined}
      // The canvas is 16:9 unless told otherwise.
      style={{ "--slide-ratio": slideRatio(slide) } as React.CSSProperties}
      selected={selected}
      title={selected ? words.previewThis : undefined}
      onSelect={() => onSelect(index)}
    />
  );
});

type PickerProps = {
  path: string;
  modified: number | null;
  slides: SlideSummary[];
  chosen: number;
  onSelect: (slide: number) => void;
};

/**
 * Picks the slide by thumbnail or by number. The number applies on Enter or when the box is left, so typing 12 never
 * picks 1 first.
 */
export function SlidePicker({ path, modified, slides, chosen, onSelect }: PickerProps) {
  const words = useWords().rules.template;
  const total = slides.length;
  const [text, setText] = useState(String(chosen));
  const [of, setOf] = useState(chosen);
  const [peek, setPeek] = useState(false);
  if (of !== chosen) {
    setOf(chosen);
    setText(String(chosen));
  }
  const typed = inRange(text, total);
  const commit = () => {
    if (typed && typed !== chosen) onSelect(typed);
    else if (!text) setText(String(chosen));
  };

  const strip = useRef<HTMLDivElement>(null);
  /** A clicked slide stays where it is: the strip must not move under the pointer. */
  const clicked = useRef(false);
  useEffect(() => {
    const element = strip.current;
    const item = element?.children[chosen - 1] as HTMLElement | undefined;
    if (element && item && !clicked.current) {
      const from = item.getBoundingClientRect().left - element.getBoundingClientRect().left;
      element.scrollLeft += from - (element.clientWidth - item.offsetWidth) / 2;
    }
    clicked.current = false;
  }, [chosen]);
  useEffect(() => {
    const element = strip.current;
    if (!element) return;
    // React's wheel listener is passive: it cannot stop the page.
    const sideways = (event: WheelEvent) => {
      if (!event.deltaY || element.scrollWidth <= element.clientWidth) return;
      event.preventDefault();
      element.scrollLeft += event.deltaY;
    };
    element.addEventListener("wheel", sideways, { passive: false });
    return () => element.removeEventListener("wheel", sideways);
  }, []);

  const latest = useRef({ chosen, onSelect });
  latest.current = { chosen, onSelect };
  const press = useCallback((slide: number) => {
    if (slide === latest.current.chosen) return setPeek(true);
    clicked.current = true;
    latest.current.onSelect(slide);
  }, []);

  return (
    <>
      <div className="kit-slidepick">
        <strong className="kit-sec">{words.pick}</strong>
        <input
          {...WHOLE_ONLY}
          className="kit-num"
          type="number"
          min={1}
          max={total}
          aria-label={words.number}
          aria-invalid={!typed}
          value={text}
          onFocus={(event) => event.target.select()}
          onChange={(event) => setText(event.target.value)}
          onBlur={commit}
          onKeyDown={(event) => event.key === "Enter" && commit()}
        />
        <span className="muted">/ {formatNumber(total)}</span>
        {text && !typed ? (
          <span className="small kit-issues" role="alert">
            {words.outOfRange(total)}
          </span>
        ) : null}
        <Button className="sg-btn--sm kit-slidepick__peek" onClick={() => setPeek(true)}>
          <Icon name="eye" size={14} />
          <span>{words.preview}</span>
        </Button>
      </div>
      {/* biome-ignore lint/a11y/useSemanticElements: a fieldset brings a frame the strip does not have */}
      <div className="kit-thumbs" ref={strip} role="group" aria-label={words.strip}>
        {slides.map((slide, index) => (
          <Thumb
            // biome-ignore lint/suspicious/noArrayIndexKey: a slide is its place
            key={index}
            path={path}
            modified={modified}
            slide={slide}
            index={index + 1}
            selected={chosen === index + 1}
            onSelect={press}
          />
        ))}
      </div>
      {peek ? (
        <AtRoot>
          <SlidePeek
            path={path}
            modified={modified}
            slides={slides}
            chosen={chosen}
            onSelect={onSelect}
            onClose={() => setPeek(false)}
          />
        </AtRoot>
      ) : null}
    </>
  );
}

// #region Preview dialog

const ZOOMS = [0.5, 0.75, 1, 1.25, 1.5, 2, 3];
const AXES = {
  x: { pos: "scrollLeft", all: "scrollWidth", seen: "clientWidth", start: "left", size: "width", client: "clientX" },
  y: { pos: "scrollTop", all: "scrollHeight", seen: "clientHeight", start: "top", size: "height", client: "clientY" },
} as const;
const SIDES = ["x", "y"] as const;

/** Follows the pointer on the window until it is released. */
function follow(move: (event: PointerEvent) => void, done: () => void) {
  const end = () => {
    window.removeEventListener("pointermove", move);
    window.removeEventListener("pointerup", end);
    window.removeEventListener("pointercancel", end);
    done();
  };
  window.addEventListener("pointermove", move);
  window.addEventListener("pointerup", end);
  window.addEventListener("pointercancel", end);
}

function SlidePeek({ path, modified, slides, chosen, onSelect, onClose }: PickerProps & { onClose: () => void }) {
  const words = useWords();
  const { files } = useServices();
  const total = slides.length;
  const [at, setAt] = useState(Math.min(chosen, total));
  const [hot, setHot] = useState<string | null>(null);
  const [over, setOver] = useState<string | null>(null);
  const [zoom, setZoom] = useState(1);
  const [page, setPage] = useState(String(at));
  const slide = slides[at - 1];
  const deck: Deck = { path, modified };
  const [picture, file] = useSlidePreview(deck, at);

  const zoomBy = useCallback(
    (step: number) => setZoom((now) => ZOOMS[Math.max(0, Math.min(ZOOMS.length - 1, ZOOMS.indexOf(now) + step))]),
    [],
  );
  const go = (to: number) => {
    if (to < 1 || to > total) return;
    setAt(to);
    setPage(String(to));
    setHot(null);
  };
  const jump = () => {
    const wanted = inRange(page, total);
    if (wanted) go(wanted);
    else setPage(String(at));
  };

  // The wheel zooms around the pointer, and dragging moves the zoomed slide.
  const view = useRef<HTMLElement>(null);
  const bars = { x: useRef<HTMLDivElement>(null), y: useRef<HTMLDivElement>(null) };
  const anchor = useRef<{ x: number; y: number; fx: number; fy: number } | null>(null);
  const dragged = useRef(false);
  /** Scrollbars drawn over the slide: each shows while the pointer is on it. */
  const syncBars = () => {
    for (const side of SIDES) {
      const element = view.current;
      const bar = bars[side].current;
      if (!element || !bar) continue;
      const { pos, all, seen, start, size } = AXES[side];
      bar.hidden = element[all] <= element[seen];
      const thumb = bar.firstElementChild as HTMLElement;
      thumb.style[start] = `${(element[pos] / element[all]) * 100}%`;
      thumb.style[size] = `${(element[seen] / element[all]) * 100}%`;
    }
  };
  useEffect(() => {
    const element = view.current;
    const frame = element?.parentElement;
    if (!element || !frame) return;
    const wheel = (event: WheelEvent) => {
      event.preventDefault();
      const box = (element.firstElementChild as HTMLElement).getBoundingClientRect();
      anchor.current = {
        x: event.clientX,
        y: event.clientY,
        fx: (event.clientX - box.left) / box.width,
        fy: (event.clientY - box.top) / box.height,
      };
      zoomBy(event.deltaY < 0 ? 1 : -1);
    };
    frame.addEventListener("wheel", wheel, { passive: false });
    return () => frame.removeEventListener("wheel", wheel);
  }, [zoomBy]);
  // biome-ignore lint/correctness/useExhaustiveDependencies: applied once the new zoom is drawn
  useLayoutEffect(() => {
    const held = anchor.current;
    const element = view.current;
    if (!held || !element) return;
    anchor.current = null;
    const box = (element.firstElementChild as HTMLElement).getBoundingClientRect();
    element.scrollLeft += box.left + held.fx * box.width - held.x;
    element.scrollTop += box.top + held.fy * box.height - held.y;
  }, [zoom]);
  useLayoutEffect(syncBars);
  /** Both bars flash when the zoom changes. */
  const shown = useRef(zoom);
  useEffect(() => {
    if (shown.current === zoom) return;
    shown.current = zoom;
    const flash = SIDES.flatMap((side) => bars[side].current ?? []);
    for (const bar of flash) bar.classList.add("is-flash");
    const timer = setTimeout(() => {
      for (const bar of flash) bar.classList.remove("is-flash");
    }, 900);
    return () => clearTimeout(timer);
  });

  const hold = (on: boolean) => {
    for (const side of SIDES) bars[side].current?.classList.toggle("is-held", on);
  };
  const pan = (event: React.PointerEvent) => {
    dragged.current = false;
    const element = view.current;
    if (event.button !== 0 || !element) return;
    const from = { x: event.clientX, y: event.clientY, left: element.scrollLeft, top: element.scrollTop };
    follow(
      (moved) => {
        const dx = moved.clientX - from.x;
        const dy = moved.clientY - from.y;
        if (!dragged.current && Math.hypot(dx, dy) < 4) return; // a shaky click is still a click
        dragged.current = true;
        element.classList.add("is-dragging");
        hold(true);
        element.scrollLeft = from.left - dx;
        element.scrollTop = from.top - dy;
      },
      () => {
        element.classList.remove("is-dragging");
        hold(false);
      },
    );
  };
  const slideBar = (side: (typeof SIDES)[number]) => (event: React.PointerEvent<HTMLDivElement>) => {
    const element = view.current;
    if (event.button !== 0 || !element) return;
    const { pos, all, start, size, client } = AXES[side];
    const bar = event.currentTarget;
    const thumb = bar.firstElementChild as HTMLElement;
    const ratio = () => element[all] / bar.getBoundingClientRect()[size];
    const box = thumb.getBoundingClientRect();
    // A press on the track jumps there.
    if (event.target !== thumb) element[pos] += (event[client] - box[start] - box[size] / 2) * ratio();
    let last = event[client];
    bar.classList.add("is-held");
    event.preventDefault();
    follow(
      (moved) => {
        element[pos] += (moved[client] - last) * ratio();
        last = moved[client];
      },
      () => bar.classList.remove("is-held"),
    );
  };

  const texts = words.rules.peek;
  return (
    <Dialog
      className="kit-peek"
      title={texts.title}
      closeLabel={words.common.close}
      icon={<Icon name="eye" size={20} />}
      onDismiss={onClose}
      onKeyDown={(event) => {
        if (event.target instanceof HTMLInputElement) return;
        if (event.key === "ArrowLeft") go(at - 1);
        else if (event.key === "ArrowRight") go(at + 1);
        else if (event.key === "+" || event.key === "=") zoomBy(1);
        else if (event.key === "-") zoomBy(-1);
        else if (event.key === "0") setZoom(1);
      }}
      actions={<Button onClick={onClose}>{words.common.close}</Button>}
    >
      <div className="kit-peek__body">
        <div className="kit-peek__stage">
          <div className="kit-peek__frame">
            <section
              className="kit-peek__view"
              ref={view}
              // biome-ignore lint/a11y/noNoninteractiveTabindex: the keyboard scrolls it
              tabIndex={0}
              aria-label={texts.view}
              data-zoomed={zoom > 1 || undefined}
              onScroll={syncBars}
              onPointerDown={pan}
              onClickCapture={(event) => {
                if (!dragged.current) return;
                event.stopPropagation();
                dragged.current = false;
              }}
            >
              <SlideStage
                className="kit-peek__slide"
                style={{ "--zoom": zoom } as React.CSSProperties}
                slide={slide}
                picture={picture}
                label={words.rules.template.slide(at)}
                hot={hot}
                setHot={setHot}
                over={over}
                setOver={setOver}
              />
            </section>
            {SIDES.map((side) => (
              <div
                key={side}
                className={`kit-peek__bar kit-peek__bar--${side}`}
                ref={bars[side]}
                aria-hidden="true"
                onPointerDown={slideBar(side)}
              >
                <span />
              </div>
            ))}
          </div>
          <div className="kit-peek__nav">
            <span className="kit-peek__tools">
              <Button
                className="sg-btn--sm"
                aria-label={texts.zoomOut}
                title={`${texts.zoomOut} (-)`}
                disabled={zoom === ZOOMS[0]}
                onClick={() => zoomBy(-1)}
              >
                <Icon name="zoom-out" size={16} />
              </Button>
              <Button className="sg-btn--sm" title={texts.fitTip} onClick={() => setZoom(1)}>
                <span className="kit-peek__fit">
                  <span>{formatPercent(zoom)}</span>
                  <Icon name="arrow-reset" size={16} />
                  <span className="sr-only">{texts.fit}</span>
                </span>
              </Button>
              <Button
                className="sg-btn--sm"
                aria-label={texts.zoomIn}
                title={`${texts.zoomIn} (+)`}
                disabled={zoom === ZOOMS[ZOOMS.length - 1]}
                onClick={() => zoomBy(1)}
              >
                <Icon name="zoom-in" size={16} />
              </Button>
              <Button
                className="sg-btn--sm"
                disabled={!file}
                onClick={() => file && void files.savePreview(file, texts.saveName(stem(path), at))}
              >
                <Icon name="download" size={14} />
                <span>{texts.save}</span>
              </Button>
            </span>
            <Button variant="primary" disabled={at === chosen} onClick={() => onSelect(at)}>
              {at === chosen ? texts.used : texts.use}
            </Button>
            <span className="kit-peek__pages">
              <Button
                className="sg-btn--sm"
                aria-label={texts.previous}
                title={texts.previous}
                disabled={at <= 1}
                onClick={() => go(at - 1)}
              >
                <Icon name="chevron-left" size={16} />
              </Button>
              <input
                {...WHOLE_ONLY}
                className="kit-num"
                type="number"
                min={1}
                max={total}
                aria-label={texts.goTo}
                aria-invalid={!inRange(page, total)}
                value={page}
                onFocus={(event) => event.target.select()}
                onChange={(event) => setPage(event.target.value)}
                onBlur={jump}
                onKeyDown={(event) => event.key === "Enter" && jump()}
              />
              <span className="small">/ {formatNumber(total)}</span>
              <Button
                className="sg-btn--sm"
                aria-label={texts.next}
                title={texts.next}
                disabled={at >= total}
                onClick={() => go(at + 1)}
              >
                <Icon name="chevron-right" size={16} />
              </Button>
            </span>
          </div>
        </div>
        <div className="kit-peek__side">
          <section>
            <strong className="kit-sec">{texts.placeholders(formatCount(slide.placeholders.length))}</strong>
            {slide.placeholders.length ? (
              <ul className="kit-peek__ph">
                {slide.placeholders.map((name) => (
                  <li key={name} className="mono" title={name}>
                    {name}
                  </li>
                ))}
              </ul>
            ) : (
              <p className="small muted">{texts.noPlaceholders}</p>
            )}
          </section>
          <section>
            <ShapeList slide={slide} hot={hot} setHot={setHot} over={over} setOver={setOver} />
          </section>
        </div>
      </div>
    </Dialog>
  );
}

// #endregion
