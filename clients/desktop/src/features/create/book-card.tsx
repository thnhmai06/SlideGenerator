import { memo, type ReactNode, useState } from "react";
import { Button } from "@/components/ui/button";
import { Fold } from "@/components/ui/fold";
import { Icon } from "@/components/ui/icon";
import { Input } from "@/components/ui/input";
import { Notice } from "@/components/ui/notice";
import { Skeleton } from "@/components/ui/skeleton";
import { Why } from "@/components/ui/why";
import type { Words } from "@/i18n/en";
import { problemText } from "@/i18n/problem-text";
import { formatCount } from "@/lib/format";
import { nameKey } from "@/lib/names";
import { EXTENSIONS, fileName, folderOf } from "@/lib/paths";
import { useServices, useWords } from "@/services/services";
import { countBook, countStep, type Entry, type Level, type Step } from "./checks";
import { firstStep, openBooks, useView, viewOf } from "./create-view";
import { DataStep } from "./data-step";
import { type Book, countSlides, hasChoices, isLocked, isUnread, madeSheets, usable } from "./draft";
import { useBook, useDraft, useDraftState, useEntries } from "./draft-context";
import { PathField } from "./path-field";
import { PictureStep, pictureSummary } from "./picture-step";
import { PreflightStep } from "./preflight-step";
import { TemplateStep, templateSummary } from "./template-step";
import { TextStep, textSummary } from "./text-step";

/** What is asked before something is lost. */
export type Ask = {
  title: string;
  confirm: string;
  icon: "delete" | "arrow-swap" | "warning" | "copy";
  body: ReactNode;
  onConfirm: () => void;
  onCancel?: () => void;
};

const twins = new WeakMap<Book[], Set<string>>();
/** The file names that more than one workbook has, found once for all cards. */
function twinNames(books: Book[]) {
  let found = twins.get(books);
  if (!found) {
    const seen = new Set<string>();
    found = new Set();
    for (const book of books) {
      const name = nameKey(fileName(book.path));
      (seen.has(name) ? found : seen).add(name);
    }
    twins.set(books, found);
  }
  return found;
}

function Count({ level, count }: { level: Level; count: number }) {
  const words = useWords();
  const text = level === "block" ? words.create.problemsCount(count) : words.create.warnings(count);
  return (
    <Why
      level={level}
      title={words.create.level[level]}
      text={words.create.means[level]}
      className={level === "block" ? "kit-issues" : "kit-warns"}
    >
      <Icon name={level === "block" ? "error-circle" : "warning"} size={14} filled title={text} />{" "}
      <span aria-hidden="true">{formatCount(count)}</span>
    </Why>
  );
}

const unreadText = (words: Words, { problem }: Book) => {
  const { failed } = words.create.book;
  if (!problem || problem.type === "Workbook.NotFound") return failed.missing;
  if (problem.type === "Workbook.Locked") return failed.busy;
  return problem.type === "Workbook.Corrupt" ? failed.corrupt : problemText(words, problem);
};

function LockPanel({ book }: { book: Book }) {
  const words = useWords();
  const draft = useDraft();
  const text = words.create.lock;
  const [password, setPassword] = useState("");
  const [shown, setShown] = useState(false);
  const [wrong, setWrong] = useState(false);
  return (
    <form
      className="kit-lock"
      data-issue="block"
      onSubmit={(event) => {
        event.preventDefault();
        setWrong(false);
        void draft.unlock(book.id, password).then((opened) => setWrong(!opened));
      }}
    >
      <strong>{text.title}</strong>
      <span className="small muted">{text.text}</span>
      <div className="kit-lock__row">
        <span className="kit-pw">
          <Input
            type={shown ? "text" : "password"}
            autoComplete="off"
            aria-label={text.label}
            placeholder={text.placeholder}
            value={password}
            onChange={(event) => {
              setPassword(event.target.value);
              setWrong(false);
            }}
          />
          <button
            type="button"
            className="kit-pw__btn"
            aria-label={shown ? text.hide : text.show}
            title={shown ? text.hide : text.show}
            aria-pressed={shown}
            onClick={() => setShown(!shown)}
          >
            <Icon name={shown ? "eye-off" : "eye"} size={16} />
          </button>
        </span>
        <Button type="submit" variant="primary" disabled={!password}>
          {text.unlock}
        </Button>
      </div>
      {wrong ? (
        <span className="small kit-issues" role="alert">
          {text.wrong}
        </span>
      ) : null}
    </form>
  );
}

/** The focus goes to the workbook that takes the place of a removed one, else to the one above, else to "Add". */
function focusNear(id: string | undefined) {
  setTimeout(() => {
    const near = id ? `[data-book="${id}"] .sg-disc__btn` : ".kit-books .sg-drop button";
    document.querySelector<HTMLElement>(near)?.focus({ preventScroll: true });
  });
}

type CardProps = { id: string; onAsk: (ask: Ask) => void; onCopy: (id: string) => void };

/** One workbook of the run and its five steps. */
export const BookCard = memo(function BookCard(props: CardProps) {
  const book = useBook(props.id);
  return book ? <Card {...props} book={book} /> : null;
});

function Card({ book, onAsk, onCopy }: CardProps & { book: Book }) {
  const words = useWords();
  const text = words.create.book;
  const { files } = useServices();
  const draft = useDraft();
  const { id, path } = book;
  const open = useView((view) => view.open === id);
  const current = useView((view) => view.steps[id]) ?? firstStep(book);
  const entries = useEntries(id);
  const twin = useDraftState((state) => twinNames(state.draft.books).has(nameKey(fileName(path))));
  const alone = useDraftState((state) => state.draft.books.length < 2);
  const [taken, setTaken] = useState<string | null>(null);

  const view = viewOf(draft);
  const books = () => draft.store.getState().draft.books;
  const locked = isLocked(book);
  const unread = isUnread(book);
  const blocks = countBook(book, entries, "block");
  const warnings = countBook(book, entries, "warn");

  const remove = () => {
    const away = () => {
      const list = books();
      const at = list.findIndex((other) => other.id === id);
      const near = list[at + 1] ?? list[at - 1];
      draft.removeBook(id);
      focusNear(near?.id);
    };
    if (!hasChoices(book)) return away();
    const ask = words.create.remove;
    onAsk({
      title: ask.title,
      confirm: ask.confirm,
      icon: "delete",
      body: (
        <>
          <p>{ask.text(fileName(path))}</p>
          <p>{ask.loses}</p>
        </>
      ),
      onConfirm: away,
    });
  };

  /* Another file starts over, so it asks first when there is something to lose. `false`: it was not taken. */
  const replace = (next: string) => {
    setTaken(null);
    if (draft.samePath(next, path)) return true;
    if (books().some((other) => other.id !== id && draft.samePath(other.path, next))) {
      setTaken(fileName(next));
      return false;
    }
    const swap = () => {
      const made = draft.replaceBook(id, next);
      openBooks(
        draft,
        books().filter((other) => other.id === made),
      );
    };
    if (!hasChoices(book)) {
      swap();
      return true;
    }
    const ask = words.create.replace;
    onAsk({
      title: ask.title,
      confirm: ask.confirm,
      icon: "arrow-swap",
      body: (
        <>
          <p>{ask.text(fileName(path), fileName(next))}</p>
          <p>{ask.loses}</p>
        </>
      ),
      onConfirm: swap,
    });
    return false;
  };
  const pickOther = async () => {
    const [next] = await files.pick({
      title: words.create.pickTitle,
      kind: words.create.pickKind,
      extensions: EXTENSIONS.workbook,
    });
    if (next) replace(next);
  };

  const slides = countSlides(book);
  const presentations = madeSheets(book).length;
  const summary = book.reading ? (
    text.reading
  ) : locked || unread ? (
    <strong className="kit-issues">
      <Icon name="error-circle" size={14} filled />{" "}
      {locked ? text.needsPassword : book.problem?.type === "Workbook.NotFound" ? text.notFound : text.unread}
    </strong>
  ) : (
    <>
      {text.summary(presentations, slides)}
      {warnings ? (
        <>
          {" · "}
          <Count level="warn" count={warnings} />
        </>
      ) : null}
      {blocks ? (
        <>
          {" · "}
          <Count level="block" count={blocks} />
        </>
      ) : null}
    </>
  );

  return (
    <Fold
      reveal
      className="kit-box"
      title={
        <span className="mono" title={path}>
          <strong>{fileName(path)}</strong>
          {twin ? <span className="kit-twin small muted">{folderOf(path)}</span> : null}
        </span>
      }
      open={open}
      onToggle={() => view.setState(({ steps }) => ({ open: open ? null : id, steps: { ...steps, [id]: current } }))}
      summary={summary}
      tone={blocks ? "error" : undefined}
      actions={
        <>
          <Button
            className="sg-btn--sm"
            aria-label={text.copy}
            title={text.copy}
            disabled={alone || !usable(book)}
            onClick={() => onCopy(id)}
          >
            <Icon name="copy" size={16} />
          </Button>
          <Button
            className="sg-btn--sm kit-destroy kit-destroy--head"
            aria-label={text.remove(fileName(path))}
            title={text.remove(fileName(path))}
            onClick={remove}
          >
            <Icon name="delete" size={16} />
          </Button>
        </>
      }
    >
      <div className="kit-pathrow kit-bookpath">
        <strong className="kit-sec">{text.path}</strong>
        <Icon name="workbook" size={16} />
        <PathField path={path} kind="workbook" label={text.path} onSettle={replace} onPick={() => void pickOther()}>
          <Button
            className="sg-btn--sm"
            aria-label={text.openFile}
            title={text.openFile}
            disabled={unread}
            onClick={() => void files.open(path)}
          >
            <Icon name="open" size={16} />
          </Button>
          <Button
            className="sg-btn--sm"
            aria-label={text.openFolder}
            title={text.openFolder}
            onClick={() => void files.reveal(path)}
          >
            <Icon name="folder-open" size={16} />
          </Button>
        </PathField>
      </div>
      {taken ? <Notice tone="danger">{text.taken(taken)}</Notice> : null}
      {unread && !book.reading ? (
        <div className="kit-unread" data-issue="block">
          <Notice tone="danger">{unreadText(words, book)}</Notice>
          <Button className="sg-btn--sm" onClick={() => void draft.readBook(id)}>
            <Icon name="arrow-reset" size={14} />
            <span>{text.retry}</span>
          </Button>
        </div>
      ) : null}
      {book.reading ? (
        <div className="kit-reading" aria-busy="true">
          <Skeleton height={44} radius="var(--radius-input)" />
          <span className="small muted" role="status">
            {text.readingLong}
          </span>
        </div>
      ) : unread ? null : locked ? (
        <LockPanel book={book} />
      ) : (
        <Steps book={book} entries={entries} current={current} />
      )}
    </Fold>
  );
}

function Steps({ book, entries, current }: { book: Book; entries: Entry[]; current: Step | 0 }) {
  const words = useWords();
  const view = viewOf(useDraft());
  const slides = countSlides(book);
  const chosen = book.sheets.filter((sheet) => sheet.included).length;
  const titles = words.create.steps;
  const step = (n: Step, title: string, summary: string, body: ReactNode) => {
    const block = countStep(book, entries, n, "block");
    const warn = countStep(book, entries, n, "warn");
    return (
      <Fold
        reveal
        badge={n}
        title={title}
        tone={block ? "error" : undefined}
        summary={
          <>
            {summary}
            {warn ? (
              <>
                {summary ? " · " : ""}
                <Count level="warn" count={warn} />
              </>
            ) : null}
            {block ? (
              <>
                {summary || warn ? " · " : ""}
                <Count level="block" count={block} />
              </>
            ) : null}
          </>
        }
        open={current === n}
        onToggle={() => view.setState(({ steps }) => ({ steps: { ...steps, [book.id]: current === n ? 0 : n } }))}
      >
        {body}
      </Fold>
    );
  };
  return (
    <div className="kit-steps">
      {step(1, titles.data, words.create.dataSummary(chosen, book.sheets.length, slides), <DataStep book={book} />)}
      {step(2, titles.template, templateSummary(book, words), <TemplateStep book={book} />)}
      {step(3, titles.texts, textSummary(book, words), <TextStep book={book} />)}
      {step(4, titles.pictures, pictureSummary(book, words), <PictureStep book={book} />)}
      {step(
        5,
        titles.output,
        words.create.book.summary(madeSheets(book).length, slides),
        <PreflightStep book={book} />,
      )}
    </div>
  );
}
