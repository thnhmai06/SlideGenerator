import { type PointerEvent as ReactPointerEvent, useEffect, useRef, useState } from "react";

export function moveItem<T>(list: readonly T[], from: number, to: number): T[] {
  const next = [...list];
  next.splice(to, 0, ...next.splice(from, 1));
  return next;
}

/** Where the item at `index` is after the one at `from` went to `to`. */
export function movedIndex(index: number, from: number, to: number): number {
  if (index === from) return to;
  if (from < to && index > from && index <= to) return index - 1;
  if (to < from && index >= to && index < from) return index + 1;
  return index;
}

const EDGE = 64;
const EDGE_SPEED = 20; // px per frame

/**
 * Scrolls the boxes around a dragged list while the pointer is in the top or bottom `EDGE` of what can be seen of them,
 * faster the closer to the edge; a box's pinned heads and foot do not count as seen. Only towards where the pointer has
 * gone from `startY`.
 */
export function scrollAtEdge(list: Element, y: number, startY: number): void {
  const boxes: Element[] = [];
  for (let box: Element | null = list; box; box = box.parentElement) {
    if (box.scrollHeight > box.clientHeight && /auto|scroll/.test(getComputedStyle(box).overflowY)) boxes.push(box);
  }
  const across = list.getBoundingClientRect();
  for (const [at, box] of boxes.entries()) {
    let top = 0;
    let bottom = window.innerHeight;
    for (const outer of boxes.slice(at)) {
      const rect = outer.getBoundingClientRect();
      top = Math.max(top, rect.top);
      bottom = Math.min(bottom, rect.bottom);
    }
    const view = box.getBoundingClientRect();
    for (let inner: Element = list; inner !== box && inner.parentElement; inner = inner.parentElement) {
      for (const beside of inner.parentElement.children) {
        if (beside === inner) continue;
        const style = getComputedStyle(beside);
        if (style.position !== "sticky") continue;
        const rect = beside.getBoundingClientRect();
        if (rect.right <= across.left || rect.left >= across.right) continue;
        if (rect.top <= view.top + Number.parseFloat(style.top) + 1) top = Math.max(top, rect.bottom);
        else if (rect.bottom >= view.bottom - Number.parseFloat(style.bottom) - 1) bottom = Math.min(bottom, rect.top);
      }
    }
    let depth = 0;
    if (y < startY && y < top + EDGE) depth = y - (top + EDGE);
    else if (y > startY && y > bottom - EDGE) depth = y - (bottom - EDGE);
    if (!depth) continue;
    const before = box.scrollTop;
    const step = Math.ceil(Math.min(1, Math.abs(depth) / EDGE) * EDGE_SPEED);
    box.scrollBy({ top: Math.sign(depth) * step, behavior: "instant" });
    if (box.scrollTop !== before) return; // at its end, the box around it goes on
  }
}

/**
 * Drag to reorder with pointer events: the file drop of the app window blocks HTML5 drag and drop on Windows. The list
 * carries `data-draglist`, `item` matches one entry, `grab(i)` goes on the `onPointerDown` of the head of entry `i`, and
 * `onMove` gets positions in that list (lists may nest). `onMove` may be called again before an asynchronous change has
 * been drawn: apply it to the order last asked for. An element with `data-rank` in an entry holds its number.
 */
export function useDragOrder({ item, onMove }: { item: string; onMove: (from: number, to: number) => void }) {
  const [dragged, setDragged] = useState<number | null>(null);
  const latest = useRef(onMove);
  latest.current = onMove;
  const drop = useRef<(() => void) | null>(null);
  useEffect(() => () => drop.current?.(), []);

  const grab = (from: number) => (event: ReactPointerEvent) => {
    const control = (event.target as Element).closest("button,input,label,a");
    // Of the controls in the head, only its own toggle may start a drag.
    if (event.button !== 0 || (control && control !== event.currentTarget && !control.hasAttribute("aria-expanded"))) {
      return;
    }
    const entry = event.currentTarget.closest<HTMLElement>(item);
    const list = entry?.closest("[data-draglist]");
    if (!entry || !list) return;
    // Pulling a row must not paint a text selection over the page.
    document.body.style.userSelect = "none";
    window.getSelection()?.removeAllRanges();
    const x = event.clientX;
    const y = event.clientY;
    const rect = entry.getBoundingClientRect();
    let at = from;
    let moved = false;
    let ghost: HTMLElement | null = null;
    let frame = 0;
    let px = x;
    let py = y;
    const move = (to: number) => {
      latest.current(at, to);
      at = to;
      setDragged(to);
    };
    /*
     * The others give way once the pointer passes their middle. Their own boxes are asked, not what is under the
     * pointer, so a gap, a bar or the edge of the window does not hide a place.
     */
    const aim = () => {
      const rows = [...list.querySelectorAll(item)].filter((row) => row.closest("[data-draglist]") === list);
      const middle = (index: number) => {
        const box = rows[index].getBoundingClientRect();
        return box.top + box.height / 2;
      };
      let to = at;
      while (to + 1 < rows.length && py > middle(to + 1)) to++;
      if (to === at) while (to > 0 && py < middle(to - 1)) to--;
      if (to === at) return;
      // The ghost takes the number of the place it moves to.
      const number = rows[to].querySelector("[data-rank]")?.textContent;
      const mine = ghost?.querySelector("[data-rank]");
      if (number && mine) mine.textContent = number;
      move(to);
    };
    const tick = () => {
      scrollAtEdge(list, py, y);
      aim();
      frame = requestAnimationFrame(tick);
    };
    const over = (pointer: PointerEvent) => {
      px = pointer.clientX;
      py = pointer.clientY;
      if (!moved && Math.hypot(px - x, py - y) < 5) return;
      // A copy of the entry follows the pointer; the entry itself stays as the slot it will land in.
      if (!moved) {
        moved = true;
        setDragged(at);
        ghost = entry.cloneNode(true) as HTMLElement;
        ghost.setAttribute("aria-hidden", "true");
        ghost.inert = true;
        for (const { name } of [...ghost.attributes]) {
          if (name.startsWith("data-")) ghost.removeAttribute(name);
        }
        ghost.classList.add("kit-ghost");
        ghost.style.width = `${rect.width}px`;
        (entry.closest(".kit") ?? document.body).appendChild(ghost);
        frame = requestAnimationFrame(tick);
      }
      if (ghost) {
        ghost.style.left = `${rect.left + px - x}px`;
        ghost.style.top = `${rect.top + py - y}px`;
      }
      aim();
    };
    const settle = () => {
      document.body.style.userSelect = "";
      window.removeEventListener("pointermove", over);
      cancelAnimationFrame(frame);
      ghost?.remove();
      setDragged(null);
    };
    const stop = () => {
      settle();
      window.removeEventListener("pointerup", end);
      window.removeEventListener("pointercancel", end);
      window.removeEventListener("keydown", cancel, true);
      drop.current = null;
    };
    const end = () => {
      stop();
      if (!moved) return;
      // The release must not also open the row.
      const eat = (click: Event) => click.stopPropagation();
      window.addEventListener("click", eat, { capture: true, once: true });
      setTimeout(() => window.removeEventListener("click", eat, { capture: true }));
    };
    // Esc puts the entry back and does nothing else. The release is still waited for, to swallow its click.
    const cancel = (key: KeyboardEvent) => {
      if (key.key !== "Escape" || !moved) return;
      key.preventDefault();
      key.stopImmediatePropagation();
      window.removeEventListener("keydown", cancel, true);
      settle();
      if (at !== from) move(from);
      setDragged(null);
    };
    drop.current = stop;
    window.addEventListener("pointermove", over);
    window.addEventListener("pointerup", end);
    window.addEventListener("pointercancel", end);
    window.addEventListener("keydown", cancel, true);
  };
  return { dragged, grab };
}
