import { type ReactNode, useId, useState } from "react";
import { Field } from "@/components/ui/field";
import { Icon } from "@/components/ui/icon";
import { Input, type InputProps } from "@/components/ui/input";
import { StatusDot } from "@/components/ui/status-dot";
import { useWords } from "@/services/services";
import type { Value, Values } from "./settings-draft";

/** The daemon's settings as the dialog shows them: what is saved under what is drafted. */
export type Form = {
  values: Values;
  edits: Values;
  /** The fields the daemon refused. */
  refused: ReadonlySet<string>;
  set: (key: string, value: Value) => void;
};

export function Marked({ dirty, children }: { dirty: boolean; children: ReactNode }) {
  const text = useWords().settings;
  return (
    <span style={{ display: "inline-flex", alignItems: "center", gap: 7 }}>
      <span>{children}</span>
      {dirty ? <StatusDot tone="warning" title={text.unsaved} /> : null}
    </span>
  );
}

type TextProps = Omit<InputProps, "form" | "name"> & {
  form: Form;
  name: string;
  label: string;
  hint?: string;
  error?: string;
};

export function TextSetting({ form, name, label, hint, error, ...input }: TextProps) {
  const id = useId();
  return (
    <Field
      htmlFor={id}
      label={<Marked dirty={name in form.edits}>{label}</Marked>}
      description={
        error ? (
          <span className="sg-tags__error" role="alert">
            {error}
          </span>
        ) : (
          hint
        )
      }
    >
      <Input
        id={id}
        value={String(form.values[name])}
        onChange={(event) => form.set(name, event.target.value)}
        aria-invalid={error ? true : undefined}
        {...input}
      />
    </Field>
  );
}

type NumberProps = Omit<TextProps, "error"> & {
  min?: number;
  /** How many of the stored unit one of the shown unit is. */
  unit?: number;
};

export function NumberSetting({ form, name, min = 0, unit = 1, ...rest }: NumberProps) {
  const text = useWords().settings;
  const shown = Math.round((Number(form.values[name]) / unit) * 100) / 100;
  const error = !form.refused.has(name) ? undefined : shown < min ? text.atLeast(min) : text.tooLarge;
  return (
    <TextSetting
      {...rest}
      form={form}
      name={name}
      error={error}
      mono
      type="number"
      inputMode="numeric"
      step={1}
      min={min}
      value={shown}
      onBeforeInput={(event) => {
        if (/\D/.test((event as unknown as { data: string | null }).data ?? "")) event.preventDefault();
      }}
      onPaste={(event) => {
        if (/\D/.test(event.clipboardData.getData("text"))) event.preventDefault();
      }}
      onChange={(event) => {
        const value = Number(event.target.value);
        // Without this a zero stays in front of what is typed after clearing the field.
        if (event.target.value !== "") event.target.value = String(value);
        form.set(name, value * unit);
      }}
    />
  );
}

export function PasswordSetting({ form, name, label }: { form: Form; name: string; label: string }) {
  const text = useWords().settings;
  const [shown, setShown] = useState(false);
  const id = useId();
  const toggle = shown ? text.hidePassword : text.showPassword;
  return (
    <Field htmlFor={id} label={<Marked dirty={name in form.edits}>{label}</Marked>}>
      <span className="kit-pw">
        <Input
          id={id}
          type={shown ? "text" : "password"}
          autoComplete="off"
          value={String(form.values[name])}
          onChange={(event) => form.set(name, event.target.value)}
        />
        <button
          type="button"
          className="kit-pw__btn"
          aria-label={toggle}
          title={toggle}
          aria-pressed={shown}
          onClick={() => setShown(!shown)}
        >
          <Icon name={shown ? "eye-off" : "eye"} size={16} />
        </button>
      </span>
    </Field>
  );
}
