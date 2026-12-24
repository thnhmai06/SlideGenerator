import { memo, useRef, useState } from "react";
import { Checkbox } from "@/components/ui/checkbox";
import { fuzzySearch } from "@/components/ui/fuzzy-search";
import { Icon } from "@/components/ui/icon";
import { Leaving } from "@/components/ui/leaving";
import { SearchField } from "@/components/ui/search-field";
import { Tip } from "@/components/ui/tip";
import type { Words } from "@/i18n/en";
import { useWords } from "@/services/services";
import { type Book, columnsOf, isSet, lacksAll, slideOf, type TextRule, textsOf, usable } from "./draft";
import { useDraft } from "./draft-context";
import { ColumnsInput, focusNext, GoneRule, RuleIntro } from "./rule-parts";

/** How many rules fit before the list scrolls; a rule is taller than a worksheet row. */
const MANY = 5;

/** What the head of the step says while it is closed. */
export const textSummary = (book: Book, words: Words): string =>
  usable(book) ? words.rules.text.summary(textsOf(book).filter((rule) => !rule.gone && isSet(rule)).length) : "";

type RowProps = {
  rule: TextRule;
  suggestions: string[];
  lacking: boolean;
  /** Where a rule without a place can move to. */
  targets: string[];
  edit: (edit: (texts: TextRule[]) => TextRule[]) => void;
};

const NO_TARGETS: string[] = [];

/** Drawn again only when its own rule changes: a template may have hundreds of placeholders. */
const Row = memo(function Row({ rule, suggestions, lacking, targets, edit }: RowProps) {
  const all = useWords();
  const words = all.rules.text;
  const { placeholder, columns, gone } = rule;
  const row = useRef<HTMLDivElement>(null);
  const flag = gone
    ? words.gone
    : !columns.length
      ? words.unset
      : lacking
        ? words.lacking(all.rules.columns.noneHasColumn)
        : null;
  const isThis = (other: TextRule) => !!other.gone && other.placeholder === placeholder;
  const leave = () => focusNext(row.current?.closest(".kit-rules") ?? null, row.current, ".kit-rule", "input");
  return (
    <div className="kit-rule" data-issue={flag ? "warn" : undefined} ref={row}>
      <span className="kit-rule__ph mono">{placeholder}</span>
      <Icon name="chevron-right" size={14} />
      {gone ? (
        <GoneRule
          name={placeholder}
          columns={columns}
          targets={targets}
          what="placeholder"
          onMove={(to) => {
            const rows = [...(row.current?.closest(".kit-rules")?.querySelectorAll(".kit-rule") ?? [])];
            rows
              .find((other) => other.querySelector(".kit-rule__ph")?.textContent === to)
              ?.querySelector("input")
              ?.focus();
            edit((texts) =>
              texts
                .filter((other) => !isThis(other))
                .map((other) => (other.placeholder === to ? { ...other, columns } : other)),
            );
          }}
          onRemove={() => {
            leave();
            edit((texts) => texts.filter((other) => !isThis(other)));
          }}
        />
      ) : (
        <ColumnsInput
          target={placeholder}
          label={words.columnsFor(placeholder)}
          placeholder={words.columnsHint}
          value={columns}
          suggestions={suggestions}
          onChange={(next) =>
            edit((texts) =>
              texts.map((other) => (other.placeholder === placeholder ? { ...other, columns: next } : other)),
            )
          }
        />
      )}
      {flag ? (
        <span className="kit-rule__flag">
          <Icon name="warning" size={14} filled /> {flag}
        </span>
      ) : null}
    </div>
  );
});

export function TextStep({ book }: { book: Book }) {
  const all = useWords();
  const words = all.rules.text;
  const draft = useDraft();
  const [query, setQuery] = useState("");
  const latest = useRef(book.id);
  latest.current = book.id;
  const [edit] = useState(
    () => (change: (texts: TextRule[]) => TextRule[]) =>
      draft.changeBook(latest.current, (now) => ({ ...now, texts: change(now.texts) })),
  );
  const slide = usable(book) ? slideOf(book) : undefined;
  if (!slide) {
    return (
      <p className="small muted">
        {words.chooseTemplate.before}
        <strong>{words.chooseTemplate.step}</strong>
        {words.chooseTemplate.after}
      </p>
    );
  }

  const notes = slide.notePlaceholders.length ? (
    <span className="kit-notes">
      <Checkbox
        checked={book.fillNotes}
        onChange={(fillNotes) => draft.changeBook(book.id, (now) => ({ ...now, fillNotes }))}
      >
        {words.notes}
      </Checkbox>
      <Tip text={words.notesTip} />
    </span>
  ) : null;
  const texts = textsOf(book);
  if (!texts.length) {
    return (
      <div className="kit-rules">
        {notes}
        <p className="small muted">{words.none}</p>
      </div>
    );
  }

  const suggestions = columnsOf(book.sheets);
  const listed = new Set(fuzzySearch(texts, query, (rule) => rule.placeholder));
  const free = texts.filter((rule) => !rule.gone && !rule.columns.length).map((rule) => rule.placeholder);
  const group = (note: boolean) => {
    const inGroup = texts.filter((rule) => !!rule.note === note);
    // The matches first, in the order of their rank; the rest keep their state out of sight.
    const ordered = [...fuzzySearch(inGroup, query, (rule) => rule.placeholder)];
    ordered.push(...inGroup.filter((rule) => !listed.has(rule)));
    return (
      <Leaving
        items={ordered.map((rule) => ({ id: rule.placeholder, rule }))}
        shown={new Set(inGroup.filter((rule) => listed.has(rule)).map((rule) => rule.placeholder))}
      >
        {({ rule }) => (
          <Row
            rule={rule}
            suggestions={suggestions}
            lacking={lacksAll(book, rule)}
            targets={rule.gone ? free : NO_TARGETS}
            edit={edit}
          />
        )}
      </Leaving>
    );
  };
  return (
    <div className="kit-rules">
      {notes}
      <RuleIntro />
      <SearchField label={words.search} clearLabel={all.common.clearSearch} value={query} onChange={setQuery} />
      {/* A list that scrolls takes the keys. */}
      <section
        className={texts.length > MANY ? "kit-rules__list kit-many" : "kit-rules__list"}
        tabIndex={texts.length > MANY ? 0 : undefined}
        aria-label={words.list}
      >
        {!listed.size ? <p className="small muted">{words.noMatch}</p> : null}
        {group(false)}
        {[...listed].some((rule) => rule.note) ? <strong className="kit-sec">{words.inNotes}</strong> : null}
        {group(true)}
      </section>
    </div>
  );
}
