import { useCallback, useEffect, useEffectEvent, useRef, useState } from "react";
import { useShallow } from "zustand/react/shallow";
import { AtRoot } from "@/components/ui/at-root";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { ConfirmDialog } from "@/components/ui/confirm-dialog";
import { DropZone } from "@/components/ui/drop-zone";
import { fuzzySearch } from "@/components/ui/fuzzy-search";
import { Icon } from "@/components/ui/icon";
import { Leaving } from "@/components/ui/leaving";
import { Notice } from "@/components/ui/notice";
import { PageHead } from "@/components/ui/page-head";
import { SearchField } from "@/components/ui/search-field";
import { Skeleton } from "@/components/ui/skeleton";
import { usePinned } from "@/components/ui/use-pinned";
import type { Problem } from "@/daemon/contract";
import { problemText } from "@/i18n/problem-text";
import { EXTENSIONS, fileName } from "@/lib/paths";
import { useMirror, useServices, useWords } from "@/services/services";
import { type Ask, BookCard } from "./book-card";
import { CopyDialog } from "./copy-dialog";
import { openBooks } from "./create-view";
import { useDraft, useDraftState } from "./draft-context";
import { RunFooter } from "./run-footer";
import { RunOptions } from "./run-options";

const NOTICE_TIME = 5000;

export function CreateScreen() {
  const words = useWords();
  const loading = useMirror((mirror) => mirror.runs === null);
  if (!loading) return <Screen />;
  return (
    <div className="kit-page">
      <PageHead icon="add" title={words.create.title} subtitle={words.create.subtitle} />
      <div className="kit-runlist" aria-busy="true" role="status" aria-label={words.common.loading}>
        {[0, 1, 2].map((row) => (
          <Skeleton key={row} height={54} radius="var(--radius-panel)" />
        ))}
      </div>
    </div>
  );
}

function Screen() {
  const words = useWords();
  const text = words.create;
  const draft = useDraft();
  const { files } = useServices();
  const [query, setQuery] = useState("");
  const [note, setNote] = useState<{ text: string } | null>(null);
  const [failed, setFailed] = useState<Problem | null>(null);
  const [copyFrom, setCopyFrom] = useState<string | null>(null);
  const [ask, setAsk] = useState<Ask | null>(null);
  /* Whether only the workbooks go; `null` while it is not asked. */
  const [clearing, setClearing] = useState<boolean | null>(null);
  const [over, setOver] = useState(false);
  const ids = useDraftState(useShallow((state) => state.draft.books.map((book) => book.id)));
  const found = useDraftState(
    useShallow((state) => fuzzySearch(state.draft.books, query, (book) => fileName(book.path)).map((book) => book.id)),
  );
  const count = ids.length;

  /* A notice leaves by itself. There is only one; saying it again restarts its time. */
  const flash = (said: string) => setNote(said ? { text: said } : null);
  useEffect(() => {
    if (!note) return;
    const timer = setTimeout(() => setNote(null), NOTICE_TIME);
    return () => clearTimeout(timer);
  }, [note]);

  /* A search never hides a workbook that was just added. */
  const before = useRef(count);
  useEffect(() => {
    if (count > before.current || !count) setQuery("");
    before.current = count;
  }, [count]);

  const add = (paths: string[]) => {
    const had = new Set(draft.store.getState().draft.books.map((book) => book.id));
    const { known, wrong } = draft.addBooks(paths);
    openBooks(
      draft,
      draft.store.getState().draft.books.filter((book) => !had.has(book.id)),
    );
    flash(
      [wrong.length ? text.skippedKind(wrong.length, wrong.map(fileName)) : "", known ? text.skippedKnown(known) : ""]
        .filter(Boolean)
        .join(" "),
    );
  };
  const pick = async () => {
    const paths = await files.pick({
      title: text.pickTitle,
      kind: text.pickKind,
      extensions: EXTENSIONS.workbook,
      many: true,
    });
    if (paths.length) add(paths);
  };

  const dropped = useEffectEvent((paths: string[]) => add(paths));
  useEffect(
    () =>
      files.onDrop({
        over: () => setOver(true),
        left: () => setOver(false),
        dropped: (paths) => {
          setOver(false);
          dropped(paths);
        },
      }),
    [files],
  );

  /* Files saved while the app was away are read again. */
  const look = useEffectEvent(() => {
    draft
      .refresh()
      .then(({ books, templates }) => {
        if (books || templates) flash(text.reread(books, templates));
      })
      .catch(() => {});
  });
  useEffect(() => {
    const listen = () => look();
    listen();
    window.addEventListener("focus", listen);
    return () => window.removeEventListener("focus", listen);
  }, []);

  /* A question left behind by leaving the screen is answered with no, or the start would wait for ever. */
  const answer = useRef<((yes: boolean) => void) | null>(null);
  useEffect(() => () => answer.current?.(false), []);
  const confirmReplace = (replaced: number) =>
    new Promise<boolean>((resolve) => {
      answer.current = resolve;
      setAsk({
        title: text.overwrite.title(replaced),
        confirm: text.overwrite.confirm,
        icon: "warning",
        body: <p>{text.overwrite.text}</p>,
        onConfirm: () => resolve(true),
        onCancel: () => resolve(false),
      });
    });

  const head = useRef<HTMLDivElement>(null);
  usePinned(head, count > 0);
  const onCopy = useCallback((id: string) => setCopyFrom(id), []);

  return (
    <div className="kit-createwrap">
      <div className="kit-page kit-create">
        <PageHead icon="add" title={text.title} subtitle={text.subtitle}>
          <Button className="sg-btn--sm kit-destroy" onClick={() => setClearing(false)}>
            <Icon name="delete" size={14} />
            <span>{text.clearAll}</span>
          </Button>
        </PageHead>
        <RunOptions />
        <div className="kit-books">
          {count ? (
            <div ref={head} className="kit-bookshead kit-run__pin">
              <strong className="kit-sec">{text.books(count)}</strong>
              <SearchField
                label={text.searchBooks}
                clearLabel={words.common.clearSearch}
                value={query}
                onChange={setQuery}
              />
            </div>
          ) : null}
          {count && !found.length ? (
            <p className="small muted" role="status">
              {text.noBookMatch}
            </p>
          ) : null}
          <Leaving items={ids.map((id) => ({ id }))} shown={new Set(found)}>
            {({ id }) => (
              <div data-book={id}>
                <BookCard id={id} onAsk={setAsk} onCopy={onCopy} />
              </div>
            )}
          </Leaving>
          <DropZone
            className={over ? "is-over" : undefined}
            label={text.drop}
            hint={text.dropHint}
            action={
              <>
                <Icon name="add" size={16} />
                <span>{text.add}</span>
              </>
            }
            onPick={() => void pick()}
          />
          {note ? <Notice tone="info">{note.text}</Notice> : null}
          {failed ? <Notice tone="danger">{problemText(words, failed)}</Notice> : null}
        </div>
      </div>
      <RunFooter confirm={confirmReplace} onFail={setFailed} onJump={() => setQuery("")} />
      {copyFrom ? <CopyDialog from={copyFrom} asking={!!ask} onAsk={setAsk} onClose={() => setCopyFrom(null)} /> : null}
      {ask ? (
        <AtRoot>
          <ConfirmDialog
            title={ask.title}
            icon={<Icon name={ask.icon} size={20} />}
            closeLabel={words.common.close}
            cancelLabel={words.common.cancel}
            confirmLabel={ask.confirm}
            onConfirm={() => {
              setAsk(null);
              ask.onConfirm();
            }}
            onCancel={() => {
              setAsk(null);
              ask.onCancel?.();
            }}
          >
            {ask.body}
          </ConfirmDialog>
        </AtRoot>
      ) : null}
      {clearing !== null ? (
        <AtRoot>
          <ConfirmDialog
            title={clearing ? text.clear.titleBooks : text.clear.title}
            icon={<Icon name="delete" size={20} />}
            closeLabel={words.common.close}
            cancelLabel={words.common.cancel}
            confirmLabel={clearing ? text.clear.confirmBooks : text.clear.confirm}
            onConfirm={() => {
              draft.clear(clearing);
              setNote(null);
              setFailed(null);
              setClearing(null);
            }}
            onCancel={() => setClearing(null)}
          >
            <p>{clearing ? text.clear.textBooks : text.clear.text}</p>
            <p>{text.clear.undone}</p>
            {count ? (
              <Checkbox checked={clearing} onChange={setClearing}>
                {text.clear.onlyBooks}
              </Checkbox>
            ) : null}
          </ConfirmDialog>
        </AtRoot>
      ) : null}
    </div>
  );
}
