import { type RefObject, useCallback, useEffect, useState, useSyncExternalStore } from "react";
import { ConnectionLost, type DaemonClient } from "@/daemon/client";
import { useServices } from "@/services/services";

/** One version of a template. A file saved again is another one. */
export type Deck = { path: string; modified: number | null };

/** Each slide is a request of its own, so the first is shown while the others are still drawn. */
const AT_ONCE = 2;

/**
 * The pictures of the slides, asked of the daemon while something waits for them: a few at a time, and each slide once for
 * each version of the file.
 */
export function createSlidePreviews(client: DaemonClient) {
  type State = {
    deck: Deck;
    /** `null`: the slide cannot be drawn. */
    known: Map<number, string | null>;
    /** How many wait for each slide, in the order they came. */
    wanted: Map<number, number>;
    listeners: Set<() => void>;
    asking: Set<number>;
  };
  const states = new Map<string, State>();
  const stateOf = (deck: Deck) => {
    const key = `${deck.path}\n${deck.modified}`;
    let state = states.get(key);
    if (!state) {
      state = { deck, known: new Map(), wanted: new Map(), listeners: new Set(), asking: new Set() };
      states.set(key, state);
    }
    return state;
  };

  function drain(state: State): void {
    for (const slide of state.wanted.keys()) {
      if (state.asking.size >= AT_ONCE) return;
      if (!state.known.has(slide) && !state.asking.has(slide)) void draw(state, slide);
    }
  }

  async function draw(state: State, slide: number): Promise<void> {
    state.asking.add(slide);
    let path: string | null = null;
    try {
      const answer = await client.send("document.template.previewSlides", { path: state.deck.path, slides: [slide] });
      path = answer.find((preview) => preview.slide === slide)?.path ?? null;
    } catch (error) {
      // The next connection asks for what is still waited for.
      if (error instanceof ConnectionLost) return void state.asking.delete(slide);
    }
    state.asking.delete(slide);
    state.known.set(slide, path);
    for (const listener of state.listeners) listener();
    drain(state);
  }
  // After a turn, when all who ask together have said what comes first.
  const soon = (state: State) => setTimeout(() => drain(state));

  client.onConnection((connected) => {
    if (!connected) return;
    for (const state of states.values()) {
      // A daemon empties the folder of the pictures when it starts.
      state.known.clear();
      soon(state);
    }
  });

  return {
    /** Waits for a slide, `first` before all others. Returns what stops waiting. */
    want(deck: Deck, slide: number, first = false): () => void {
      const state = stateOf(deck);
      const waiting = (state.wanted.get(slide) ?? 0) + 1;
      if (first) state.wanted = new Map([[slide, waiting], ...[...state.wanted].filter(([other]) => other !== slide)]);
      else state.wanted.set(slide, waiting);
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

/** The picture of a slide, asked for while `seen`, `first` before others: its address for the page and its file. `null`: there is none. */
export function useSlidePreview(
  deck: Deck,
  slide: number,
  seen = true,
  first = false,
): [url: string | undefined, file: string | null | undefined] {
  const { client, files } = useServices();
  let previews = caches.get(client);
  if (!previews) {
    previews = createSlidePreviews(client);
    caches.set(client, previews);
  }
  const { path, modified } = deck;
  useEffect(
    () => (seen ? previews.want({ path, modified }, slide, first) : undefined),
    [previews, path, modified, slide, seen, first],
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
