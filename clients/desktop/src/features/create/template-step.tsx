import type { Words } from "@/i18n/en";
import type { Book } from "./draft";

/** What the head of the step says while it is closed. */
export const templateSummary = (_book: Book, _words: Words): string => "";

export function TemplateStep(_: { book: Book }) {
  return null;
}
