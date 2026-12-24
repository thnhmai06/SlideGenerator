import { useStore } from "zustand";
import { type Services, useServices } from "@/services/services";
import type { Entry } from "./checks";
import type { Book } from "./draft";
import { createDraftStore, type DraftState, type DraftStore } from "./draft-store";

const stores = new WeakMap<Services, DraftStore>();

/** The draft lives as long as the app, so reading goes on while another tab is shown. */
export function useDraft(): DraftStore {
  const services = useServices();
  let store = stores.get(services);
  if (!store) {
    store = createDraftStore({ ...services, storage: localStorage });
    stores.set(services, store);
  }
  return store;
}

/** A part of the draft. The component draws again when that part changes. */
export function useDraftState<T>(select: (state: DraftState) => T): T {
  return useStore(useDraft().store, select);
}

export const useBook = (id: string): Book | undefined =>
  useDraftState(({ draft }) => draft.books.find((book) => book.id === id));

const NONE: Entry[] = [];
/** What the daemon says about the worksheets of a workbook. */
export const useEntries = (id: string): Entry[] => useDraftState(({ preflight }) => preflight.entries.get(id) ?? NONE);
