import { type RefObject, useCallback, useEffect, useState, useSyncExternalStore } from "react";
import { ConnectionLost, type DaemonClient } from "@/daemon/client";
import { useServices } from "@/services/services";

/** One version of a template. A file saved again is another one. */
export type Deck = { path: string; modified: number | null };

const BATCH = 4;

/**
 * The pictures of the slides, asked of the daemon while something waits for them: a few at a time, one request in flight
 * for each template, and each slide once for each version of the file.
 */
export function createSlidePreviews(client: DaemonClient) {
  type State = {
    deck: Deck;
    /** `null`: the slide cannot be drawn. */
    known: Map<number, string | null>;
    /** How many wait for each slide, in the order they came. */
    wanted: Map<number, number>;
    listeners: Set<() => void>;
    busy: boolean;
  };
  const states = new Map<string, State>();
  const stateOf = (deck: Deck) => {
    const key = `${deck.path}\n${deck.modified}`;
    let state = states.get(key);
    if (!state) {
      state = { deck, known: new Map(), wanted: new Map(), listeners: new Set(), busy: false };
      states.set(key, state);
    }
    return state;
  };

  async function drain(state: State): Promise<void> {
    if (state.busy) return;
    state.busy = true;
    for (;;) {
      const slides = [...state.wanted.keys()].filter((slide) => !state.known.has(slide)).slice(0, BATCH);
      if (!slides.length) break;
      try {
        const answer = await client.send("document.template.previewSlides", { path: state.deck.path, slides });
        const paths = new Map(answer.map((preview) => [preview.slide, preview.path]));
        for (const slide of slides) state.known.set(slide, paths.get(slide) ?? null);
      } catch (error) {
        // The next connection asks for what is still waited for.
        if (error instanceof ConnectionLost) break;
        for (const slide of slides) state.known.set(slide, null);
      }
      for (const listener of state.listeners) listener();
    }
    state.busy = false;
  }
  // After a turn, so those who ask together share a request.
  const soon = (state: State) => setTimeout(() => void drain(state));

  client.onConnection((connected) => {
    if (!connected) return;
    for (const state of states.values()) {
      // A daemon empties the folder of the pictures when it starts.
      state.known.clear();
      soon(state);
    }
  });

  return {
    /** Waits for a slide. Returns what stops waiting. */
    want(deck: Deck, slide: number): () => void {
      const state = stateOf(deck);
      state.wanted.set(slide, (state.wanted.get(slide) ?? 0) + 1);
      if (!state.known.has(slide)) soon(state);
      return () => {
        const left = (state.wanted.get(slide) ?? 1) - 1;
        if (left) state.wanted.set(slide, left);
        else state.wanted.delete(slide);
      };
    },
    /** The file of the picture. `undefined`: not there yet. */
    get: (deck: Deck, slide: number) => stateOf(deck).known.get(slide),
    subscribe(deck: Deck, listener: () => void): () => void {
      const { listeners } = stateOf(deck);
      listeners.add(listener);
      return () => void listeners.delete(listener);
    },
  };
}

const caches = new WeakMap<DaemonClient, ReturnType<typeof createSlidePreviews>>();

/** The picture of a slide, asked for while `seen`: its address for the page and its file. `null`: there is none. */
export function useSlidePreview(
  deck: Deck,
  slide: number,
  seen = true,
): [url: string | undefined, file: string | null | undefined] {
  const { client, files } = useServices();
  let previews = caches.get(client);
  if (!previews) {
    previews = createSlidePreviews(client);
    caches.set(client, previews);
  }
  const { path, modified } = deck;
  useEffect(
    () => (seen ? previews.want({ path, modified }, slide) : undefined),
    [previews, path, modified, slide, seen],
  );
  const subscribe = useCallback(
    (listener: () => void) => previews.subscribe({ path, modified }, listener),
    [previews, path, modified],
  );
  const file = useSyncExternalStore(subscribe, () => previews.get({ path, modified }, slide));
  return [file ? files.previewUrl(file) : undefined, file];
}

/** Whether an element is in view, so that what it shows is asked for and drawn only then. */
export function useInView(ref: RefObject<Element | null>): boolean {
  const [seen, setSeen] = useState(false);
  useEffect(() => {
    const element = ref.current;
    if (!element) return;
    const watch = new IntersectionObserver((entries) => setSeen(entries[entries.length - 1].isIntersecting));
    watch.observe(element);
    return () => watch.disconnect();
  }, [ref]);
  return seen;
}
