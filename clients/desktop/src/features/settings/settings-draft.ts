import { createStore, type StoreApi } from "zustand/vanilla";
import type { DeepPartial, Settings } from "@/daemon/contract";
import type { Mirror } from "@/daemon/mirror";

export type Value = string | number | boolean;
/** Settings by their path, such as `network.retry.timeout`, which is how `Settings.OutOfRange` names them. */
export type Values = Record<string, Value>;

export type Draft = {
  /** Only what differs from what is saved. */
  edits: Values;
  /** What was saved when the first edit was made. */
  base: Values | null;
};
export const NO_DRAFT: Draft = { edits: {}, base: null };

/** `update` is left out: About owns it. */
export function flatten({ update: _, ...settings }: Settings): Values {
  const values: Values = {};
  const walk = (part: object, prefix: string) => {
    for (const [key, value] of Object.entries(part)) {
      if (typeof value === "object") walk(value, `${prefix}${key}.`);
      else values[prefix + key] = value;
    }
  };
  walk(settings, "");
  return values;
}

export function nest(changes: Values): DeepPartial<Settings> {
  const whole: Record<string, unknown> = {};
  for (const [path, value] of Object.entries(changes)) {
    const keys = path.split(".");
    const last = keys.pop() as string;
    let part = whole;
    for (const key of keys) {
      part[key] ??= {};
      part = part[key] as Record<string, unknown>;
    }
    part[last] = value;
  }
  return whole;
}

export function edit(draft: Draft, saved: Values, key: string, value: Value): Draft {
  return follow({ edits: { ...draft.edits, [key]: value }, base: draft.base ?? saved }, saved);
}

/** After a change of what is saved, what is equal to it now is no edit. */
export function follow(draft: Draft, saved: Values): Draft {
  const left = Object.entries(draft.edits).filter(([key, value]) => saved[key] !== value);
  return left.length ? { edits: Object.fromEntries(left), base: draft.base } : NO_DRAFT;
}

/** Whether something was saved since the draft began that is not the draft's own. */
export function changedElsewhere({ edits, base }: Draft, saved: Values): boolean {
  if (!base || !Object.entries(edits).some(([key, value]) => saved[key] !== value)) return false;
  return Object.keys(saved).some((key) => saved[key] !== base[key] && saved[key] !== edits[key]);
}

/** The draft as the daemon will store it: it takes a blank font as Arial, and the draft must match to be over. */
export function ready(draft: Draft): Draft {
  const font = draft.edits["preview.fallbackFont"];
  if (typeof font !== "string" || font.trim()) return draft;
  return { ...draft, edits: { ...draft.edits, "preview.fallbackFont": "Arial" } };
}

export function toDefaults(saved: Values, defaults: Values): Values {
  return Object.fromEntries(Object.entries(defaults).filter(([key, value]) => saved[key] !== value));
}

const drafts = new WeakMap<StoreApi<Mirror>, StoreApi<Draft>>();

/** The draft outlives the dialog, so a shortcut that closes it loses nothing. */
export function draftOf(mirror: StoreApi<Mirror>): StoreApi<Draft> {
  let store = drafts.get(mirror);
  if (!store) {
    const made = createStore<Draft>(() => NO_DRAFT);
    mirror.subscribe(({ settings }, before) => {
      if (settings && settings !== before.settings) made.setState(follow(made.getState(), flatten(settings)), true);
    });
    drafts.set(mirror, made);
    store = made;
  }
  return store;
}
