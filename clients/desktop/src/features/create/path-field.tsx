import { type ReactNode, useState } from "react";
import { Button } from "@/components/ui/button";
import { Icon } from "@/components/ui/icon";
import { Input } from "@/components/ui/input";
import type { Words } from "@/i18n/en";
import { canType, cleanPath, type FileKind, type PathProblem, pathProblem, settlePath } from "@/lib/paths";
import { useServices, useWords } from "@/services/services";

export type PathFieldProps = {
  path: string;
  kind: FileKind | "folder";
  /** The accessible name of the field. */
  label: string;
  /**
   * A folder is told with every keystroke. A file is told once it is left or Enter is pressed, and only when the path
   * can be right; `false` says it was not taken, so the field shows `path` again.
   */
  onSettle: (path: string) => unknown;
  /** Without it there is no button that picks. */
  onPick?: () => void;
  pickLabel?: string;
  /** What someone else says about `path`. */
  problem?: string | null;
  /** An emptied field is told too. */
  optional?: boolean;
  placeholder?: string;
  /** Stands between the field and the button that picks. */
  children?: ReactNode;
};

function pathText(words: Words, os: string, found: PathProblem): string {
  const text = words.create.path;
  if (found.type === "reserved") return text.reserved(found.name);
  if (found.type === "extension") return text.extension(found.extensions);
  if (found.type === "notFull") return text.notFull(os);
  return text[found.type];
}

/** A path that reads as text until used: select and copy it, or paste another. */
export function PathField(props: PathFieldProps) {
  const { path, kind, label, onSettle, onPick, pickLabel, problem, optional, placeholder, children } = props;
  const words = useWords();
  const { os } = useServices().machine;
  const live = kind === "folder";
  const [text, setText] = useState(path);
  const [of, setOf] = useState(path);
  const [found, setFound] = useState<PathProblem | null>(null);
  const [refused, setRefused] = useState(false);
  if (of !== path) {
    setOf(path);
    setText(path);
    setFound(null);
    setRefused(false);
  }

  const shown = live ? pathProblem(os, path, kind) : found;
  const message = refused ? words.create.path.refused : shown ? pathText(words, os, shown) : problem;
  const invalid = !!(shown || problem);
  const reset = () => {
    setText(path);
    setFound(null);
    setRefused(false);
  };
  const commit = () => {
    const next = settlePath(os, text);
    if (live) {
      if (next !== path) onSettle(next);
      return;
    }
    if (next === path || (!next && !optional)) return reset();
    const wrong = next ? pathProblem(os, next, kind) : null;
    setFound(wrong);
    if (!wrong && onSettle(next) === false) reset();
  };

  const box = (
    <div className="kit-pathbox" data-issue={invalid ? "block" : undefined}>
      <Input
        mono
        spellCheck={false}
        aria-label={label}
        aria-invalid={invalid}
        title={path}
        placeholder={placeholder}
        value={live ? path : text}
        onFocus={live ? undefined : (event) => event.target.select()}
        onChange={(event) => {
          const next = cleanPath(event.target.value);
          const fine = canType(os, next);
          setRefused(!fine);
          if (!fine) return;
          if (live) onSettle(next);
          else {
            setText(next);
            setFound(null);
          }
        }}
        onBlur={commit}
        onKeyDown={(event) => {
          if (event.key === "Enter" && !event.ctrlKey && !event.metaKey) commit();
          if (event.key === "Escape" && !live) reset();
        }}
      />
      {message ? (
        <span className="small kit-issues" role="alert">
          {message}
        </span>
      ) : null}
    </div>
  );
  return (
    <>
      {live ? box : <div className="kit-pathinput">{box}</div>}
      {children}
      {onPick ? (
        <Button className={live ? "kit-write" : "sg-btn--sm kit-write"} onClick={onPick}>
          <Icon name={live ? "folder-open" : "arrow-swap"} size={live ? 16 : 14} />
          <span>{pickLabel ?? (live ? words.create.path.choose : words.create.path.change)}</span>
        </Button>
      ) : null}
    </>
  );
}
