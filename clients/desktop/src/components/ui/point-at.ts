import { isStill } from "./motion";

/** Brings a row into view, marks it for a moment and puts the focus on its first control. */
export function pointAt(row: HTMLElement) {
  // A long list jumps inside its own area and only the page glides: two smooth scrolls at once stop each other.
  let list = row.parentElement?.closest<HTMLElement>(".kit-many,.kit-run__many");
  while (list) {
    const off = row.getBoundingClientRect().top - list.getBoundingClientRect().top;
    list.scrollTop += off - (list.clientHeight - row.offsetHeight) / 2;
    list = list.parentElement?.closest<HTMLElement>(".kit-many,.kit-run__many");
  }
  row.scrollIntoView({ block: "center", behavior: isStill() ? "auto" : "smooth" });
  (row.querySelector("input") ?? row.querySelector("button"))?.focus({ preventScroll: true });
  const ring = "0 0 0 2px var(--accent)";
  row.animate([{ boxShadow: ring }, { boxShadow: ring, offset: 0.7 }, { boxShadow: "0 0 0 2px transparent" }], 1800);
}
