import { useStore } from "zustand";
import { createStore, type StoreApi } from "zustand/vanilla";
import type { Step } from "./checks";
import type { Book } from "./draft";
import { useDraft } from "./draft-context";
import type { DraftStore } from "./draft-store";

/** Which workbook is open, and which step in each: one at a time, and 0 is none. */
export type View = { open: string | null; steps: Record<string, Step | 0> };

const views = new WeakMap<DraftStore, StoreApi<View>>();

export function viewOf(draft: DraftStore): StoreApi<View> {
  let view = views.get(draft);
  if (!view) {
    view = createStore<View>(() => ({ open: null, steps: {} }));
    views.set(draft, view);
  }
  return view;
}

export function useView<T>(select: (view: View) => T): T {
  return useStore(viewOf(useDraft()), select);
}

/** The step a workbook starts at: its template until it has one. */
export const firstStep = (book: Book): Step => (book.template ? 1 : 2);

/** Shows the last of the workbooks that were just put in the list. */
export function openBooks(draft: DraftStore, books: Book[]) {
  const last = books.at(-1);
  if (!last) return;
  viewOf(draft).setState(({ steps }) => ({
    open: last.id,
    steps: { ...steps, ...Object.fromEntries(books.map((book) => [book.id, firstStep(book)])) },
  }));
}
