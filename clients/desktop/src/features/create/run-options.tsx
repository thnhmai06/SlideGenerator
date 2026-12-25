import { useMemo } from "react";
import { Checkbox } from "@/components/ui/checkbox";
import { Field } from "@/components/ui/field";
import { Input } from "@/components/ui/input";
import { Segmented } from "@/components/ui/segmented";
import { Tip } from "@/components/ui/tip";
import { nameKey } from "@/lib/names";
import { unfinished } from "@/services/navigation";
import { useMirror, useServices, useWords } from "@/services/services";
import { type Draft, runName } from "./draft";
import { useDraft, useDraftState } from "./draft-context";
import { runProblems } from "./draft-store";
import { PathField } from "./path-field";

/** The names that runs have already. */
export function useTakenNames(): ReadonlySet<string> {
  const runs = useMirror((mirror) => mirror.runs);
  return useMemo(() => new Set(runs?.map((run) => nameKey(run.name))), [runs]);
}

/** What holds for the run as a whole. */
export function RunOptions() {
  const words = useWords();
  const text = words.create;
  const draft = useDraft();
  const { files } = useServices();
  const taken = useTakenNames();
  const name = useDraftState((state) => runName(state.draft, taken));
  const noName = useDraftState((state) => runProblems(state, name.trim()).noName);
  const nameTaken = useDraftState((state) => runProblems(state, name.trim()).nameTaken);
  const folderRefused = useDraftState((state) => runProblems(state, name.trim()).folderRefused);
  const folder = useDraftState((state) => state.draft.saveFolder);
  const type = useDraftState((state) => state.draft.presentationType);
  const local = useDraftState((state) => state.draft.allowLocalPaths);
  const running = useMirror(
    (mirror) => !!mirror.runs?.some((run) => nameKey(run.name) === nameKey(name) && unfinished(run)),
  );
  const set = (change: Partial<Draft>) => draft.change((now) => ({ ...now, ...change }));
  const wrong = noName ? text.noName : nameTaken ? text.nameTaken(running ? "progress" : "results") : null;
  const pickFolder = async () => {
    const picked = await files.pickFolder({ title: text.pickFolderTitle, from: folder || undefined });
    if (picked) set({ saveFolder: picked });
  };

  return (
    <section className="kit-inputs" aria-label={text.title}>
      <Field
        label={
          <>
            {text.name}
            <Tip text={text.nameTip} />
          </>
        }
        className="kit-inputs__name"
        data-issue={wrong ? "block" : undefined}
        description={
          wrong ? (
            <strong className="kit-issues" role="alert">
              {wrong}
            </strong>
          ) : null
        }
      >
        <Input
          value={name}
          maxLength={100}
          aria-label={text.name}
          aria-invalid={wrong ? true : undefined}
          onChange={(event) =>
            set({
              // biome-ignore lint/suspicious/noControlCharactersInRegex: control characters are what is removed
              name: event.target.value.replace(/[\u0000-\u001f\u007f]/g, "").replace(/^\s+/, ""),
              named: true,
            })
          }
          onBlur={() => {
            const { name: typed, named } = draft.store.getState().draft;
            if (named) set({ name: typed.trim(), named: !!typed.trim() });
          }}
        />
      </Field>
      <Field
        label={
          <>
            {text.folder}
            <Tip text={text.folderTip} />
          </>
        }
        className="kit-inputs__folder"
      >
        <PathField
          path={folder}
          kind="folder"
          label={text.folder}
          problem={folderRefused ? text.folderRefused : null}
          onSettle={(saveFolder) => set({ saveFolder })}
          onPick={() => void pickFolder()}
        />
      </Field>
      <Field
        label={
          <>
            {text.format}
            <Tip text={text.formatTip} />
          </>
        }
      >
        <Segmented
          label={text.formatLabel}
          value={type}
          onChange={(presentationType) => set({ presentationType })}
          options={[
            { value: "Pptx", label: ".pptx" },
            { value: "Ppsx", label: ".ppsx" },
          ]}
        />
      </Field>
      <div className="kit-inputs__local">
        <Checkbox checked={local} onChange={(allowLocalPaths) => set({ allowLocalPaths })}>
          {text.localPaths}
        </Checkbox>
        <Tip text={text.localPathsTip} />
      </div>
    </section>
  );
}
