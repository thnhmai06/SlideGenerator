import { useEffect, useEffectEvent, useRef } from "react";
import { useShallow } from "zustand/react/shallow";
import { Button } from "@/components/ui/button";
import { Icon } from "@/components/ui/icon";
import { isStill } from "@/components/ui/motion";
import { StickyFooter } from "@/components/ui/sticky-footer";
import { Why } from "@/components/ui/why";
import { ProblemError } from "@/daemon/client";
import type { Problem } from "@/daemon/contract";
import { pathProblem } from "@/lib/paths";
import { useServices, useWords } from "@/services/services";
import { countStep, type Level, NO_ENTRIES, STEPS } from "./checks";
import { viewOf } from "./create-view";
import { countSlides, isLocked, isReading, isUnread, runName } from "./draft";
import { useDraft, useDraftState } from "./draft-context";
import { runProblems, totals } from "./draft-store";
import { useTakenNames } from "./run-options";

type Props = {
  /** Asked when presentations would be replaced. */
  confirm: (replaced: number) => Promise<boolean>;
  /** Why the start failed, or `null` when one begins. */
  onFail: (problem: Problem | null) => void;
  /** Before a jump: a search may hide the workbook it goes to. */
  onJump: () => void;
};

/** The totals, the way to the next problem, and Run. */
export function RunFooter({ confirm, onFail, onJump }: Props) {
  const words = useWords();
  const text = words.create.footer;
  const draft = useDraft();
  const { navigation, machine } = useServices();
  const taken = useTakenNames();
  const sum = useDraftState(
    useShallow((state) => ({
      ...totals(state, runName(state.draft, taken).trim(), machine.os),
      books: state.draft.books.length,
      slides: state.draft.books.reduce(
        (all, book) => all + (isReading(book) || book.problem ? 0 : countSlides(book)),
        0,
      ),
    })),
  );

  /* Each press goes to the next step that has one, and after the last back to the first; with Shift the other way. */
  const last = useRef<Partial<Record<Level, string>>>({});
  const jump = (level: Level, back: boolean) => {
    const state = draft.store.getState();
    const places: { key: string; book?: string; step?: (typeof STEPS)[number]; field?: "name" | "folder" }[] = [];
    if (level === "block") {
      const { noName, nameTaken, folderRefused } = runProblems(state, draft.nameNow());
      if (noName || nameTaken) places.push({ key: "name", field: "name" });
      if (folderRefused || pathProblem(machine.os, state.draft.saveFolder, "folder"))
        places.push({ key: "folder", field: "folder" });
    }
    for (const book of state.draft.books) {
      if (isReading(book)) continue;
      if (isLocked(book) || isUnread(book)) {
        if (level === "block") places.push({ key: book.id, book: book.id });
        continue;
      }
      const entries = state.preflight.entries.get(book.id) ?? NO_ENTRIES;
      for (const step of STEPS)
        if (countStep(book, entries, step, level)) places.push({ key: book.id + step, book: book.id, step });
    }
    const at = places.findIndex((place) => place.key === last.current[level]);
    const place = places[back ? (at > 0 ? at : places.length) - 1 : (at + 1) % places.length];
    if (!place) return;
    last.current[level] = place.key;
    onJump();
    const { book, step, field } = place;
    if (book) viewOf(draft).setState(({ steps }) => ({ open: book, steps: step ? { ...steps, [book]: step } : steps }));
    // Once the boxes have rolled open.
    setTimeout(() => {
      const inside = field ? `.kit-inputs__${field}` : `[data-book="${book}"]`;
      const mark = document.querySelector(`${inside}[data-issue], ${inside} [data-issue="${level}"]`);
      (
        mark ??
        document.querySelector(`${inside} .kit-steps > .sg-disc.is-open`) ??
        document.querySelector(inside)
      )?.scrollIntoView({
        block: "center",
        behavior: isStill() ? "auto" : "smooth",
      });
    }, 300);
  };

  const start = async () => {
    // Ctrl+Enter can come from inside a field: it is left first, so what was typed counts.
    const active = document.activeElement;
    if (active instanceof HTMLElement && active.closest(".kit-create")) active.blur();
    await new Promise((resolve) => setTimeout(resolve));
    if (document.querySelector('[role="dialog"]')) return;
    const wrong = document.querySelector<HTMLElement>('.kit-create [aria-invalid="true"]');
    if (wrong) {
      wrong.scrollIntoView({ block: "center" });
      wrong.focus();
      return;
    }
    onFail(null);
    try {
      const name = await draft.start(confirm);
      if (name) navigation.setState({ tab: "progress", target: { run: name } });
    } catch (error) {
      onFail(error instanceof ProblemError ? error.problem : { type: "Daemon.Failed", message: String(error) });
    }
  };
  const onKey = useEffectEvent((event: KeyboardEvent) => {
    if (event.key !== "Enter" || !(event.ctrlKey || event.metaKey)) return;
    event.preventDefault();
    void start();
  });
  useEffect(() => {
    const listen = (event: KeyboardEvent) => onKey(event);
    window.addEventListener("keydown", listen);
    return () => window.removeEventListener("keydown", listen);
  }, []);

  const count = (level: Level, value: number) =>
    value ? (
      <Why
        level={level}
        title={words.create.level[level]}
        text={words.create.means[level]}
        className={`kit-jump kit-jump--${level}`}
        onClick={(event) => jump(level, event.shiftKey)}
      >
        <Icon name={level === "block" ? "error-circle" : "warning"} size={14} filled />{" "}
        {level === "block" ? words.create.problemsCount(value) : words.create.warnings(value)}
      </Why>
    ) : null;

  return (
    <StickyFooter
      summary={
        sum.books ? (
          <>
            <span>{text.books(sum.books)}</span>
            <span>{text.presentations(sum.presentations)}</span>
            <span>{text.slides(sum.slides)}</span>
            {count("warn", sum.warnings)}
            {count("block", sum.blocks)}
          </>
        ) : (
          <span>{text.empty}</span>
        )
      }
    >
      {sum.reading ? (
        <span className="small muted" role="status">
          {text.reading(sum.reading)}
        </span>
      ) : null}
      <Button variant="primary" disabled={!sum.canStart} title={text.runTip} onClick={() => void start()}>
        <Icon name="play" size={16} filled />
        <span>{text.run}</span>
      </Button>
    </StickyFooter>
  );
}
