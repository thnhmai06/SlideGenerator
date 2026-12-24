import { Button } from "@/components/ui/button";
import { Icon } from "@/components/ui/icon";
import { Notice } from "@/components/ui/notice";
import type { Words } from "@/i18n/en";
import { problemText } from "@/i18n/problem-text";
import { EXTENSIONS, fileName, folderOf } from "@/lib/paths";
import { useServices, useWords } from "@/services/services";
import { type Book, fitRules, isEmpty, slideOf, usable } from "./draft";
import { useDraft } from "./draft-context";
import { PathField } from "./path-field";
import { SlidePicker } from "./slide-picker";

/** What the head of the step says while it is closed. */
export function templateSummary(book: Book, words: Words): string {
  const { template } = book;
  if (!template) return words.rules.template.notChosen;
  const name = fileName(template.path);
  return usable(book) && slideOf(book) ? words.rules.template.summary(name, template.slide) : name;
}

export function TemplateStep({ book }: { book: Book }) {
  const all = useWords();
  const words = all.rules.template;
  const { files } = useServices();
  const draft = useDraft();
  const { template } = book;
  const pick = async () => {
    const [path] = await files.pick({ title: words.choose, kind: words.kind, extensions: EXTENSIONS.template });
    if (path) draft.setTemplate(book.id, path);
  };

  if (!template) {
    return (
      <div className="kit-unread">
        <Notice tone="danger">{words.none}</Notice>
        <Button variant="primary" onClick={() => void pick()}>
          <Icon name="slide" size={16} />
          <span>{words.choose}</span>
        </Button>
      </div>
    );
  }
  const { path, file } = template;
  const failed = file?.problem ? problemText(all, file.problem) : file && isEmpty(file) ? words.empty : null;

  return (
    <>
      <div className="kit-pathrow">
        <strong className="kit-sec">{words.path}</strong>
        <Icon name="slide" size={16} />
        <PathField
          kind="template"
          label={words.path}
          path={path}
          onSettle={(next) => {
            // The same file under another spelling is not another template.
            if (usable(book) && draft.samePath(next, path)) return false;
            draft.setTemplate(book.id, next);
          }}
          onPick={() => void pick()}
        >
          <Button
            className="sg-btn--sm"
            aria-label={words.openFile}
            title={words.openFile}
            disabled={!!file?.problem}
            onClick={() => void files.open(path)}
          >
            <Icon name="open" size={16} />
          </Button>
          <Button
            className="sg-btn--sm"
            aria-label={words.openFolder}
            title={words.openFolder}
            onClick={() => void files.reveal(folderOf(path))}
          >
            <Icon name="folder-open" size={16} />
          </Button>
        </PathField>
      </div>
      {!file ? (
        <p className="small muted" role="status">
          {words.reading}
        </p>
      ) : failed ? (
        <div className="kit-unread" data-issue="block">
          <Notice tone="danger">{failed}</Notice>
          <Button className="sg-btn--sm" onClick={() => draft.retryTemplate(book.id)}>
            <Icon name="arrow-reset" size={14} />
            <span>{words.retry}</span>
          </Button>
        </div>
      ) : (
        <SlidePicker
          // Another template starts its strip anew.
          key={path}
          path={path}
          modified={file.modified}
          slides={file.slides}
          chosen={template.slide}
          onSelect={(slide) =>
            draft.changeBook(book.id, (now) =>
              now.template ? fitRules({ ...now, template: { ...now.template, slide } }, "pick") : now,
            )
          }
        />
      )}
    </>
  );
}
