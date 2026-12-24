import { Fragment, useState } from "react";
import { AtRoot } from "@/components/ui/at-root";
import { Button } from "@/components/ui/button";
import { Dialog } from "@/components/ui/dialog";
import { Dropdown } from "@/components/ui/dropdown";
import { Icon } from "@/components/ui/icon";
import { TagInput } from "@/components/ui/tag-input";
import { useWords } from "@/services/services";
import { spelled } from "./draft";

/** The columns of one rule, typed as tags. */
export function ColumnsInput({
  value,
  suggestions,
  target,
  label,
  placeholder,
  onChange,
}: {
  value: string[];
  /** The columns of the worksheets in use. */
  suggestions: string[];
  target: string;
  label: string;
  placeholder: string;
  onChange: (columns: string[]) => void;
}) {
  const words = useWords().rules.columns;
  return (
    <TagInput
      target={target}
      label={label}
      placeholder={placeholder}
      value={spelled(value, suggestions)}
      suggestions={suggestions}
      onChange={onChange}
      tagLabel={words.tag}
      removeLabel={words.remove}
      selectionLabel={words.selected}
      takenText={words.taken}
      missingText={words.missing}
    />
  );
}

/** How several columns are used, and the way into the typing tips: the same line heads both replacement steps. */
export function RuleIntro() {
  const words = useWords();
  const tips = words.rules.tips;
  const [open, setOpen] = useState(false);
  return (
    <>
      <div className="kit-rules__intro small muted">
        <span>{words.rules.columns.intro}</span>
        <button type="button" className="kit-tiplink" aria-haspopup="dialog" onClick={() => setOpen(true)}>
          <Icon name="lightbulb" size={14} />
          {tips.open}
        </button>
      </div>
      {open ? (
        <AtRoot>
          <Dialog
            title={tips.title}
            closeLabel={words.common.close}
            icon={<Icon name="lightbulb" size={20} />}
            variant="tips"
            onDismiss={() => setOpen(false)}
            bar={
              <Button variant="primary" onClick={() => setOpen(false)}>
                {words.common.close}
              </Button>
            }
          >
            {tips.groups.map((group) => (
              <section key={group.name} className="kit-tips">
                <h4>{group.name}</h4>
                <dl>
                  {group.rows.map(([keys, what]) => (
                    <div key={what}>
                      <dt>
                        {keys.map((combo, index) => (
                          <Fragment key={String(combo)}>
                            {index ? ` ${tips.or} ` : null}
                            {typeof combo === "string"
                              ? combo
                              : combo.map((key, at) => (
                                  <Fragment key={key}>
                                    {at ? " + " : null}
                                    <kbd>{key}</kbd>
                                  </Fragment>
                                ))}
                          </Fragment>
                        ))}
                      </dt>
                      <dd>{what}</dd>
                    </div>
                  ))}
                </dl>
              </section>
            ))}
          </Dialog>
        </AtRoot>
      ) : null}
    </>
  );
}

/** A rule whose place the saved template no longer has: move what was chosen, or drop it. */
export function GoneRule({
  name,
  columns,
  targets,
  what,
  onMove,
  onRemove,
}: {
  name: string;
  columns: string[];
  targets: string[];
  what: "placeholder" | "shape";
  onMove: (to: string) => void;
  onRemove: () => void;
}) {
  const words = useWords().rules.columns;
  return (
    <div className="kit-gone">
      {columns.length ? (
        <span className="small muted">
          {words.assigned} <span className="mono">{columns.join(", ")}</span>
        </span>
      ) : null}
      <div className="kit-gone__act">
        {targets.length ? (
          <Dropdown
            value=""
            label={words.move(name)}
            placeholder={words.moveTo(what)}
            options={targets}
            onChange={onMove}
            style={{ width: 240 }}
          />
        ) : null}
        <Button className="sg-btn--sm" aria-label={words.dropOf(name)} onClick={onRemove}>
          <Icon name="delete" size={14} />
          <span>{words.drop}</span>
        </Button>
      </div>
    </div>
  );
}

/**
 * Puts the focus on the row that takes the place of the one about to go, so the keyboard is not left nowhere.
 * `rows` and `fallback` are selectors inside `root`.
 */
export function focusNext(root: Element | null, row: Element | null, rows: string, fallback: string) {
  const all = [...(root?.querySelectorAll(rows) ?? [])];
  const at = row ? all.indexOf(row) : -1;
  const next = all[at + 1] ?? all[at - 1];
  (next?.querySelector<HTMLElement>("input, button") ?? root?.querySelector<HTMLElement>(fallback))?.focus();
}
