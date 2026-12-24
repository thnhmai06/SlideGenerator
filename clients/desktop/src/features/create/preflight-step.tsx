import { type ReactNode, useLayoutEffect, useRef } from "react";
import { Notice } from "@/components/ui/notice";
import { pointAt } from "@/components/ui/point-at";
import { PreflightItem } from "@/components/ui/preflight-item";
import type { Problem } from "@/daemon/contract";
import { problemText } from "@/i18n/problem-text";
import { unfinished } from "@/services/navigation";
import { useServices, useWords } from "@/services/services";
import { entryIssue, hasNoRule } from "./checks";
import { viewOf } from "./create-view";
import { type Book, countRows } from "./draft";
import { useDraft, useEntries } from "./draft-context";
import type { DraftStore } from "./draft-store";

/** As many files as are in view; the rest is a scroll away. */
const IN_VIEW = 8;

/** Opens step 1 at a worksheet, once that step has rolled open. */
function showSheet(draft: DraftStore, book: string, sheet: string) {
  viewOf(draft).setState(({ steps }) => ({ steps: { ...steps, [book]: 1 } }));
  requestAnimationFrame(() => {
    const row = document.querySelector<HTMLElement>(`[data-book="${book}"] [data-sheet="${CSS.escape(sheet)}"]`);
    if (!row) return;
    const rolls = row.closest(".sg-disc__body")?.getAnimations() ?? [];
    void Promise.allSettled(rolls.map((roll) => roll.finished)).then(() =>
      setTimeout(() => pointAt(row, row.querySelector("input") ?? undefined), 50),
    );
  });
}

/** Step 5: the presentations the run would make of this workbook. */
export function PreflightStep({ book }: { book: Book }) {
  const words = useWords();
  const text = words.create.output;
  const draft = useDraft();
  const { mirror, navigation } = useServices();
  const entries = useEntries(book.id);
  const list = useRef<HTMLDivElement>(null);

  // Rows differ in height, so the first one out of view is measured.
  useLayoutEffect(() => {
    const element = list.current;
    if (!element) return;
    const [first] = element.children as HTMLCollectionOf<HTMLElement>;
    const next = element.children[IN_VIEW] as HTMLElement | undefined;
    const gap = Number.parseFloat(getComputedStyle(element).rowGap) || 0;
    element.style.maxHeight = first && next ? `${next.offsetTop - first.offsetTop - gap}px` : "";
  });

  if (hasNoRule(book))
    return (
      <Notice tone="danger" data-issue="block">
        {text.noRule}
      </Notice>
    );
  if (!entries.length) return <p className="small muted">{text.none}</p>;

  const goRun = (path: string) => {
    // A run that is over can have made the same file before.
    const runs = (mirror.getState().runs ?? []).toSorted((a, b) => Number(unfinished(b)) - Number(unfinished(a)));
    for (const run of runs) {
      for (const workbook of run.workbooks) {
        const sheet = workbook.worksheets.find((other) => draft.samePath(other.presentation, path));
        if (!sheet) continue;
        navigation.setState({
          tab: unfinished(run) ? "progress" : "results",
          target: { run: run.name, workbook: workbook.name, worksheet: sheet.name },
        });
        return;
      }
    }
  };
  const hint = (problem: Problem | "tooLong"): ReactNode => {
    const { hints } = text;
    if (problem === "tooLong") return hints.tooLong;
    if (problem.type === "Workbook.NotFound") return hints.workbookNotFound;
    if (problem.type === "Template.NotFound") return hints.templateNotFound;
    if (problem.type === "Presentation.OverwritesInput") return hints.overwritesInput;
    if (problem.type === "Presentation.WillOverwrite") return hints.willOverwrite;
    if (problem.type !== "Presentation.UsedByAnotherRun") return null;
    return (
      <span>
        <button type="button" className="kit-sheetgo" title={text.goRunTip} onClick={() => goRun(problem.path)}>
          {text.goRun}
        </button>
        {hints.usedByRun}
      </span>
    );
  };
  const sheets = new Map(book.sheets.map((sheet) => [sheet.name, sheet]));

  return (
    <div className="kit-filelist">
      <strong className="kit-sec">{text.head(entries.length)}</strong>
      {/* biome-ignore lint/a11y/noNoninteractiveTabindex: a scrolling region must be reachable by keyboard. */}
      {/* biome-ignore lint/a11y/useSemanticElements: a list of its own items is not a form group. */}
      <div className="kit-preflight" ref={list} tabIndex={0} role="group" aria-label={text.list}>
        {entries.map((entry) => {
          const issue = entryIssue(entry);
          const level = issue?.level ?? "ok";
          const sheet = sheets.get(entry.sheet);
          return (
            <PreflightItem
              key={entry.result.presentation}
              level={level}
              levelLabel={words.create.level[level]}
              path={entry.result.presentation}
              problem={
                !issue ? undefined : issue.problem === "tooLong" ? text.tooLong : problemText(words, issue.problem)
              }
              hint={issue ? hint(issue.problem) : null}
              source={
                <>
                  {text.from}{" "}
                  <button
                    type="button"
                    className="kit-sheetgo mono"
                    title={text.goSheet}
                    onClick={() => showSheet(draft, book.id, entry.sheet)}
                  >
                    {entry.sheet}
                  </button>
                </>
              }
              aside={sheet ? words.create.footer.slides(countRows(sheet)) : null}
              data-issue={issue?.level}
            />
          );
        })}
      </div>
    </div>
  );
}
