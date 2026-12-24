import { useState } from "react";
import { AtRoot } from "@/components/ui/at-root";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { Dialog } from "@/components/ui/dialog";
import { fuzzySearch } from "@/components/ui/fuzzy-search";
import { Icon } from "@/components/ui/icon";
import { Leaving } from "@/components/ui/leaving";
import { SearchField } from "@/components/ui/search-field";
import { fileName, folderOf } from "@/lib/paths";
import { useWords } from "@/services/services";
import type { Ask } from "./book-card";
import { type Book, hasRules, hasTwin, isLocked, isUnread } from "./draft";
import { useDraft, useDraftState } from "./draft-context";

type Props = { from: string; asking: boolean; onAsk: (ask: Ask) => void; onClose: () => void };

/** Gives the template and the rules of one workbook to others. */
export function CopyDialog({ from, asking, onAsk, onClose }: Props) {
  const words = useWords();
  const text = words.create.copy;
  const draft = useDraft();
  const books = useDraftState((state) => state.draft.books);
  const [chosen, setChosen] = useState<ReadonlySet<string>>(new Set());
  const [query, setQuery] = useState("");
  const source = books.find((book) => book.id === from);
  if (!source) return null;

  const same = (book: Book) =>
    !!book.template && !!source.template && draft.samePath(book.template.path, source.template.path);
  /* A workbook that has not been read cannot take rules: its columns are unknown. */
  const why = (book: Book) =>
    book.reading ? text.reading : isUnread(book) ? text.unread : isLocked(book) ? text.locked : null;
  const targets = books.filter((book) => book !== source);
  const shown = fuzzySearch(targets, query, (book) => fileName(book.path)).toSorted(
    (a, b) => Number(same(b)) - Number(same(a)),
  );
  const open = shown.filter((book) => !why(book));
  const all = open.length > 0 && open.every((book) => chosen.has(book.id));
  const take = targets.filter((book) => chosen.has(book.id));
  const set = (ids: string[], on: boolean) =>
    setChosen((now) => {
      const next = new Set(now);
      for (const id of ids) on ? next.add(id) : next.delete(id);
      return next;
    });

  const apply = () => {
    draft.copyTo(from, chosen);
    onClose();
  };
  const submit = () => {
    if (!take.some(hasRules)) return apply();
    onAsk({
      title: text.overTitle,
      confirm: text.overConfirm,
      icon: "copy",
      body: <p>{text.overText}</p>,
      onConfirm: apply,
    });
  };
  const state = (book: Book) =>
    why(book) ??
    (!book.template ? text.noTemplate : same(book) ? text.same : text.replaces(fileName(book.template.path)));

  return (
    <AtRoot>
      <Dialog
        wide
        className="kit-copydlg"
        // The question lies on top of this dialog, which then takes no input.
        inert={asking}
        title={text.title}
        closeLabel={words.common.close}
        icon={<Icon name="copy" size={20} />}
        onDismiss={onClose}
        actions={
          <>
            <Button onClick={onClose}>{words.common.cancel}</Button>
            <Button variant="primary" disabled={!take.length} onClick={submit}>
              {text.confirm}
            </Button>
          </>
        }
      >
        <div className="sg-confirm">
          <p>{text.intro(fileName(source.path))}</p>
          <SearchField label={text.search} clearLabel={words.common.clearSearch} value={query} onChange={setQuery} />
          {targets.length > 1 ? (
            <Checkbox
              checked={all}
              mixed={!all && open.some((book) => chosen.has(book.id))}
              onChange={() =>
                set(
                  open.map((book) => book.id),
                  !all,
                )
              }
            >
              {text.selectAll(open.length)}
            </Checkbox>
          ) : null}
          <div className="kit-copylist">
            <Leaving
              items={[...shown, ...targets.filter((book) => !shown.includes(book))]}
              shown={new Set(shown.map((book) => book.id))}
            >
              {(book) => (
                <div className={why(book) ? "kit-copyrow is-off" : "kit-copyrow"} title={book.path}>
                  <Checkbox checked={chosen.has(book.id)} disabled={!!why(book)} onChange={(on) => set([book.id], on)}>
                    <span className="mono">{fileName(book.path)}</span>
                    {hasTwin(books, book) ? <span className="kit-twin small muted">{folderOf(book.path)}</span> : null}
                  </Checkbox>
                  <span className={!why(book) && same(book) ? "small muted is-same" : "small muted"}>
                    {state(book)}
                  </span>
                </div>
              )}
            </Leaving>
            {shown.length ? null : <p className="small muted">{words.create.noBookMatch}</p>}
          </div>
          <ul className="kit-copynote small muted">
            {[text.noteSame, text.noteOther].map(([head, body]) => (
              <li key={head}>
                <strong>{head}</strong> {body}
              </li>
            ))}
          </ul>
        </div>
      </Dialog>
    </AtRoot>
  );
}
