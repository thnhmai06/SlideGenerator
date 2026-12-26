import { isStill } from "./motion";

const RING = "0 0 0 2px var(--accent)";

/** Brings an item into view, puts the focus on `control`, its first one by default, and marks it for a moment. */
export function pointAt(element: HTMLElement, control = element.querySelector<HTMLElement>("input, button")): void {
  // A list jumps inside its own box and only the page glides: two smooth scrolls at once stop each other.
  let list = element.parentElement?.closest<HTMLElement>(".kit-many, .kit-run__many");
  while (list) {
    const above = element.getBoundingClientRect().top - list.getBoundingClientRect().top;
    list.scrollTop += above - (list.clientHeight - element.offsetHeight) / 2;
    list = list.parentElement?.closest<HTMLElement>(".kit-many, .kit-run__many");
  }
  element.scrollIntoView({ block: "center", behavior: isStill() ? "auto" : "smooth" });
  control?.focus({ preventScroll: true });
  element.animate(
    [{ boxShadow: RING }, { boxShadow: RING, offset: 0.7 }, { boxShadow: "0 0 0 2px transparent" }],
    1800,
  );
}

/** The same for a row that can be too far away to be drawn: it is empty until some frames after it was scrolled to. */
export function pointAtRow(find: () => HTMLElement | null, frames = 60): void {
  const row = find();
  if (row && !row.querySelector("input, button") && frames) {
    row.scrollIntoView({ block: "nearest" });
    requestAnimationFrame(() => pointAtRow(find, frames - 1));
  } else if (row) pointAt(row);
}
