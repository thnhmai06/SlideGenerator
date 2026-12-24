import type { Words } from "@/i18n/en";
import type { Book } from "./draft";

/** What the head of the step says while it is closed. */
export const textSummary = (_book: Book, _words: Words): string => "";

export function TextStep(_: { book: Book }) {
  return null;
}
