import { memo, useEffect, useRef, useState } from "react";
import { Checkbox } from "@/components/ui/checkbox";
import { Dropdown } from "@/components/ui/dropdown";
import { Field } from "@/components/ui/field";
import { Fold, useRoll } from "@/components/ui/fold";
import { fuzzySearch } from "@/components/ui/fuzzy-search";
import { Leaving } from "@/components/ui/leaving";
import { Notice } from "@/components/ui/notice";
import { SearchField } from "@/components/ui/search-field";
import { Segmented } from "@/components/ui/segmented";
import { useNear } from "@/components/ui/use-near";
import { WHOLE_ONLY } from "@/components/ui/whole-only";
import type { PreviewRow, Problem } from "@/daemon/contract";
import type { Words } from "@/i18n/en";
import { problemText } from "@/i18n/problem-text";
import { formatNumber } from "@/lib/format";
import { useServices, useWords } from "@/services/services";
import { hasNoData } from "./checks";
import {
  type Book,
  columnKey,
  countRows,
  type Filter,
  type HeaderIssue,
  hasSeparator,
  headerIssues,
  isValid,
  lacksSome,
  rowRange,
  type Sheet,
  usedColumns,
} from "./draft";
import { useBook, useDraft } from "./draft-context";
import { toFile, toFilter } from "./request";

/** A list longer than this scrolls in its own area, so the steps below stay in reach. */
const MANY = 10;
const PREVIEW_ROWS = 20;

const issueText = (words: Words, issue: HeaderIssue) =>
  issue.type === "twice" ? words.create.data.twice(issue.columns.join(", ")) : words.create.data[issue.type];

/** Step 1: the worksheets and their rows. */
export function DataStep({ book }: { book: Book }) {
  const words = useWords();
  const text = words.create.data;
  const draft = useDraft();
  const [query, setQuery] = useState("");
  const [previewing, setPreviewing] = useState<string | null>(null);
  const listed = fuzzySearch(book.sheets, query, (sheet) => sheet.name);
  const names = new Set(listed.map((sheet) => sheet.name));
  const all = listed.length > 0 && listed.every((sheet) => sheet.included);
  const many = book.sheets.length > MANY;
  const used = [...usedColumns(book)].join("\n");
  const list = useRef<HTMLDivElement>(null);
  const { isNear, look } = useNear(list, many ? listed.length : 0);
  // Those that do not match come last, so the places of the others are known.
  const rows = [...listed, ...book.sheets.filter((sheet) => !names.has(sheet.name))];

  return (
    <>
      {hasSeparator(book) ? (
        <Field label={text.separator}>
          <Dropdown
            label={text.separator}
            placeholder={text.separators.auto}
            value={book.separator}
            onChange={(separator) => void draft.setSeparator(book.id, separator)}
            options={[
              { value: "", label: text.separators.auto },
              { value: ",", label: text.separators.comma },
              { value: ";", label: text.separators.semicolon },
              { value: "\t", label: text.separators.tab },
              { value: "|", label: text.separators.pipe },
            ]}
          />
        </Field>
      ) : null}
      {book.sheets.length ? (
        <div className="kit-selectall">
          <Checkbox
            checked={all}
            disabled={!listed.length}
            mixed={!all && listed.some((sheet) => sheet.included)}
            onChange={() =>
              draft.changeBook(book.id, (now) => ({
                ...now,
                sheets: now.sheets.map((sheet) => (names.has(sheet.name) ? { ...sheet, included: !all } : sheet)),
              }))
            }
          >
            {query.trim() ? text.selectFound(listed.length) : text.selectAll}
          </Checkbox>
          <SearchField label={text.search} clearLabel={words.common.clearSearch} value={query} onChange={setQuery} />
        </div>
      ) : null}
      {/* A long list scrolls, so the keyboard has to reach it. */}
      <div
        ref={list}
        className={many ? "kit-sheets kit-many" : "kit-sheets"}
        onScroll={many ? look : undefined}
        {...(many ? { tabIndex: 0, role: "region", "aria-label": text.sheets } : null)}
      >
        {listed.length || !book.sheets.length ? null : <p className="small muted">{text.noMatch}</p>}
        <Leaving items={rows.map((sheet, index) => ({ id: sheet.name, sheet, index }))} shown={names}>
          {({ sheet, index }) => {
            // A worksheet that is rolling up still shows its notices.
            const on = sheet.included ? sheet : { ...sheet, included: true };
            return (
              <SheetRow
                bookId={book.id}
                sheet={sheet}
                near={!many || isNear(index)}
                many={many}
                used={used}
                orphan={lacksSome(book, on)}
                notes={headerIssues(book, on)
                  .map((issue) => issueText(words, issue))
                  .join("\n")}
                previewing={previewing === sheet.name}
                onPreview={setPreviewing}
              />
            );
          }}
        </Leaving>
      </div>
      {hasNoData(book) ? (
        <Notice tone="danger" data-issue="block">
          {text.noData}
        </Notice>
      ) : null}
    </>
  );
}

type RowProps = {
  bookId: string;
  sheet: Sheet;
  /** Close to what the list shows. */
  near: boolean;
  many: boolean;
  /** The columns some rule reads, one per line. */
  used: string;
  orphan: boolean;
  /** What is odd about the column names, one per line. */
  notes: string;
  previewing: boolean;
  onPreview: (name: string | null) => void;
};

/*
 * Only strings, flags and the worksheet itself, so an edit of one row draws that row. A workbook can have thousands, so a
 * row is empty until it comes near, and stays drawn from then on. What the footer leads to is always drawn.
 */
const SheetRow = memo(function SheetRow(props: RowProps) {
  const { near, sheet, orphan, notes } = props;
  const [drawn, setDrawn] = useState(near);
  if (near && !drawn) setDrawn(true);
  if (near || drawn || (sheet.included && (orphan || notes || !isValid(sheet.filter)))) return <DrawnRow {...props} />;
  return (
    <div className="kit-sheet" data-sheet={sheet.name} style={{ contain: "size", containIntrinsicSize: "80px" }} />
  );
});

function DrawnRow(props: RowProps) {
  const { bookId, sheet, many, used, orphan, notes, previewing, onPreview } = props;
  const words = useWords();
  const text = words.create.data;
  const draft = useDraft();
  const [shown, ref] = useRoll<HTMLDivElement>(sheet.included, ".kit-sheet", ".kit-sheet__more");
  const edit = (change: Partial<Sheet>) =>
    draft.changeBook(bookId, (book) => ({
      ...book,
      sheets: book.sheets.map((other) => (other.name === sheet.name ? { ...other, ...change } : other)),
    }));
  const count = countRows(sheet);
  const bad = sheet.included && !isValid(sheet.filter);
  const flag = sheet.included ? "warn" : undefined;

  return (
    <div
      className={sheet.included ? "kit-sheet" : "kit-sheet is-off"}
      data-sheet={sheet.name}
      // Rows out of view are not laid out; there can be hundreds.
      style={many ? { contentVisibility: "auto", containIntrinsicSize: "auto 80px" } : undefined}
    >
      <div className="kit-sheet__head" ref={ref}>
        <Checkbox checked={sheet.included} onChange={(included) => edit({ included })} label={text.include(sheet.name)}>
          <span className="mono">
            <strong>{sheet.name}</strong>
          </span>
        </Checkbox>
        <span className="muted small">{text.rows(sheet.rows)}</span>
        <FilterEditor sheet={sheet} onChange={(filter) => edit({ filter })} />
        <span className={bad ? "kit-sheet__n is-bad" : "kit-sheet__n"} data-issue={bad ? "block" : undefined}>
          {bad ? text.badFilter : sheet.included && count ? text.slides(count) : text.skipped}
        </span>
      </div>
      {shown ? (
        <div className="kit-sheet__more">
          {orphan ? (
            <Notice tone="warn" data-issue={flag}>
              {text.orphan}
            </Notice>
          ) : null}
          {notes
            ? notes.split("\n").map((note) => (
                <Notice key={note} tone="warn" data-issue={flag}>
                  {note}
                </Notice>
              ))
            : null}
          <SheetPreview
            bookId={bookId}
            sheet={sheet}
            used={used}
            open={previewing}
            onToggle={() => onPreview(previewing ? null : sheet.name)}
          />
        </div>
      ) : null}
    </div>
  );
}

function FilterEditor({ sheet, onChange }: { sheet: Sheet; onChange: (filter: Filter) => void }) {
  const text = useWords().create.data;
  const { filter } = sheet;
  const field = (key: "from" | "to" | "part" | "parts", label: string, width = 64) => (
    <input
      {...WHOLE_ONLY}
      className="kit-num"
      type="number"
      min="1"
      aria-label={label}
      value={filter[key] ?? ""}
      style={{ width }}
      onChange={({ target }) => {
        // An emptied field stays empty, and is not valid, instead of turning into 0.
        if (/^0\d/.test(target.value)) target.value = String(Number(target.value));
        onChange({ ...filter, [key]: target.value === "" ? null : Number(target.value) });
      }}
    />
  );
  return (
    <span className="kit-filter">
      <Segmented
        size="sm"
        label={text.filter}
        value={filter.kind}
        onChange={(kind) => onChange({ from: 1, to: sheet.rows, part: 1, parts: 2, ...filter, kind })}
        options={[
          { value: "all", label: text.all },
          { value: "range", label: text.range },
          { value: "part", label: text.part },
        ]}
      />
      {filter.kind === "range" ? (
        <span className="kit-filter__in">
          {field("from", text.from)}
          <span>-</span>
          {field("to", text.to)}
        </span>
      ) : null}
      {filter.kind === "part" ? (
        <span className="kit-filter__in">
          {field("part", text.partNumber, 52)}
          <span>/</span>
          {field("parts", text.partCount, 52)}
        </span>
      ) : null}
    </span>
  );
}

/* Follows the filter once it is valid and the typing has paused, so the daemon is not asked on every key. */
function useSettled(filter: Filter) {
  const [settled, setSettled] = useState(() => (isValid(filter) ? filter : null));
  useEffect(() => {
    if (!isValid(filter)) return;
    const timer = setTimeout(() => setSettled(filter), 500);
    return () => clearTimeout(timer);
  }, [filter]);
  return settled;
}

type PreviewProps = { bookId: string; sheet: Sheet; used: string; open: boolean; onToggle: () => void };

function SheetPreview({ bookId, sheet, used, open, onToggle }: PreviewProps) {
  const text = useWords().create.data;
  const filter = useSettled(sheet.filter);
  const [first, last] = filter ? rowRange({ ...sheet, filter }) : [1, 0];
  const total = Math.max(0, last - first + 1);
  return (
    <>
      {filter ? (
        <p className="small muted">
          {total ? text.using(first, last, total) : sheet.rows ? text.noneInRange : text.emptySheet}
        </p>
      ) : null}
      <Fold title={text.preview} open={open} onToggle={onToggle}>
        {filter ? (
          <>
            {total ? <p className="small muted">{text.showing(Math.min(PREVIEW_ROWS, total))}</p> : null}
            <PreviewTable bookId={bookId} sheet={sheet} filter={filter} used={used} />
          </>
        ) : null}
      </Fold>
    </>
  );
}

function PreviewTable({ bookId, sheet, filter, used }: { bookId: string; sheet: Sheet; filter: Filter; used: string }) {
  const words = useWords();
  const text = words.create.data;
  const { client } = useServices();
  const book = useBook(bookId);
  const [read, setRead] = useState<{ rows: PreviewRow[] } | { problem: Problem } | null>(null);
  const request = book && JSON.stringify([toFile(book), sheet.name, toFilter(filter), book.modified]);

  // biome-ignore lint/correctness/useExhaustiveDependencies: `request` says all that is asked, and when the file changed
  useEffect(() => {
    if (!book) return;
    let here = true;
    client
      .send("document.workbook.previewRows", {
        workbook: toFile(book),
        worksheet: sheet.name,
        rowFilter: toFilter(filter),
      })
      .then(({ rows }) => here && setRead({ rows }))
      .catch(
        (error) => here && setRead({ problem: error.problem ?? { type: "Daemon.Failed", message: String(error) } }),
      );
    return () => {
      here = false;
    };
  }, [request, client]);

  if (read && "problem" in read) return <Notice tone="danger">{problemText(words, read.problem)}</Notice>;
  const keys = sheet.headers.map(columnKey);
  const inUse = new Set(used.split("\n"));
  // Of two columns with one name only the first is read.
  const mark = (i: number) => (keys[i] && inUse.has(keys[i]) && keys.indexOf(keys[i]) === i ? "is-used" : undefined);
  return (
    // biome-ignore lint/a11y/useSemanticElements: a section would not say what it is without its own heading
    // biome-ignore lint/a11y/noNoninteractiveTabindex: a scrolling region must be reachable by keyboard.
    <div className="kit-table" tabIndex={0} role="region" aria-label={text.previewOf(sheet.name)} aria-busy={!read}>
      <table>
        <thead>
          <tr>
            <th className="kit-rowno" aria-label={text.rowNumber} />
            {sheet.headers.map((header, i) => (
              // biome-ignore lint/suspicious/noArrayIndexKey: two columns can have one name
              <th key={i} className={mark(i)} title={header}>
                {header.trim() ? header : <span className="muted">{text.nameLess}</span>}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {read?.rows.map(({ row, values }) => (
            <tr key={row}>
              <td className="kit-rowno">{formatNumber(row)}</td>
              {values.map((value, i) => (
                // biome-ignore lint/suspicious/noArrayIndexKey: the cells follow the columns
                <td key={i} className={mark(i)} title={value}>
                  {value}
                </td>
              ))}
            </tr>
          ))}
          {read && !read.rows.length ? (
            <tr>
              <td className="kit-rowno" />
              <td className="kit-empty" colSpan={sheet.headers.length || 1}>
                <span>{text.noContent}</span>
              </td>
            </tr>
          ) : null}
        </tbody>
      </table>
    </div>
  );
}
