import { createContext, type ReactNode, useContext, useEffect } from "react";
import { AtRoot } from "@/components/ui/at-root";
import { ConfirmDialog } from "@/components/ui/confirm-dialog";
import { Icon } from "@/components/ui/icon";
import type { Run } from "@/daemon/contract";
import type { Words } from "@/i18n/en";
import { useWords } from "@/services/services";
import { filesOf, type Sheet, sheetsOf } from "./runs";
import type { RunTab } from "./runs-view";

export type Confirm = { icon: "stop" | "delete"; title: string; confirm: string; body: string[]; run: () => void };

/** What the frame of a tab gives its rows. It never changes, so it draws none of them again. */
export type Frame = {
  tab: RunTab;
  ask: (confirm: Confirm) => void;
  /** Goes to the next warning or failure among `sheets`; `scope` is the row that was pressed. */
  jump: (scope: string, run: string, sheets: Sheet[], level: "warn" | "block", back: boolean) => void;
};

export const FrameContext = createContext<Frame | null>(null);
export function useFrame(): Frame {
  const frame = useContext(FrameContext);
  if (!frame) throw new Error("FrameContext is missing");
  return frame;
}

// #region Wording

const hiddenLine = (words: Words, hidden: number) => (hidden ? [words.runs.confirm.hidden(hidden)] : []);

export function stopConfirm(words: Words, count: number, hidden: number, run: () => void): Confirm {
  const { confirm } = words.runs;
  return {
    icon: "stop",
    title: confirm.stopTitle(count),
    confirm: confirm.stop,
    body: [confirm.kept, confirm.noResume, ...hiddenLine(words, hidden)],
    run,
  };
}

export function stopAllConfirm(words: Words, runs: number, count: number, hidden: number, run: () => void): Confirm {
  const { confirm } = words.runs;
  return {
    icon: "stop",
    title: confirm.stopAllTitle(runs),
    confirm: confirm.stopAll,
    body: [confirm.keptOf(count), confirm.noResume, ...hiddenLine(words, hidden)],
    run,
  };
}

/** `runs` are those the worksheets are of. `all`: the whole of Results goes. */
export function deleteConfirm(
  words: Words,
  { runs, sheets, hidden, all }: { runs: Run[]; sheets: Sheet[]; hidden: number; all?: boolean },
  run: () => void,
): Confirm {
  const { confirm } = words.runs;
  const { made, short } = filesOf(sheets);
  const keys = new Set(sheets.map((sheet) => sheet.key));
  const gone = runs.filter((item) => sheetsOf(item).every((sheet) => keys.has(sheet.key)));
  return {
    icon: "delete",
    title: all ? confirm.deleteAllTitle(runs.length, sheets.length) : confirm.deleteTitle(sheets.length),
    confirm: all ? confirm.deleteAll : confirm.delete,
    body: [
      confirm.history,
      ...(made ? [confirm.filesStay(made)] : []),
      ...(short ? [confirm.short(short)] : []),
      ...(sheets.some((sheet) => sheet.status === "Failed") ? [confirm.noRetry] : []),
      // Deleting everything says it already.
      ...(!all && gone.length ? [confirm.emptied(gone.map((item) => item.name))] : []),
      ...hiddenLine(words, hidden),
    ],
    run,
  };
}

// #endregion

export function RunConfirm({ spec, onClose }: { spec: Confirm; onClose: () => void }): ReactNode {
  const words = useWords();
  // What is behind is out of reach. Set after the dialog noted what had the focus, taken off before it gives it back.
  useEffect(() => {
    const behind = document.querySelector<HTMLElement>(".kit > div");
    if (!behind || behind.inert) return;
    behind.inert = true;
    return () => {
      behind.inert = false;
    };
  }, []);
  return (
    <AtRoot>
      <ConfirmDialog
        title={spec.title}
        icon={<Icon name={spec.icon} size={18} />}
        closeLabel={words.common.close}
        cancelLabel={words.common.cancel}
        confirmLabel={spec.confirm}
        onCancel={onClose}
        onConfirm={() => {
          onClose();
          spec.run();
        }}
      >
        {spec.body.map((line) => (
          <p key={line}>{line}</p>
        ))}
      </ConfirmDialog>
    </AtRoot>
  );
}
