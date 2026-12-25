import type { MouseEvent } from "react";
import { Field } from "@/components/ui/field";
import { Segmented } from "@/components/ui/segmented";
import { SettingRow } from "@/components/ui/setting-row";
import { Switch } from "@/components/ui/switch";
import { ThemeOption } from "@/components/ui/theme-option";
import { LANGUAGES, type Theme } from "@/services/preferences";
import { usePreferences, useServices, useWords } from "@/services/services";

export type ThemeChoice = { theme: Theme; choose: (theme: Theme, event: MouseEvent) => void };

// The colors of each theme as they are, whatever the theme in use.
const SWATCHES = [
  ["light", "#ffffff", "#2b2b2b"],
  ["dark", "#1a1b1e", "#d4d4d4"],
  ["system", "linear-gradient(90deg,#ffffff 50%,#1a1b1e 50%)", "#8a8a8a"],
] as const;

/** The settings of the app itself. They apply at once. */
export function Appearance({ theme }: { theme: ThemeChoice }) {
  const words = useWords();
  const text = words.settings;
  const { preferences, machine } = useServices();
  const language = usePreferences((now) => now.language);
  const closeToTray = usePreferences((now) => now.closeToTray);
  const isMac = machine.os === "macos";
  const closing = isMac ? text.closeToDock : text.closeToTray;
  const note = isMac ? text.closeToDockNote : text.closeToTrayNote;
  const tray = (on: boolean) => preferences.setState({ closeToTray: on });
  return (
    <div className="kit-set__grid">
      <Field label={text.language}>
        <Segmented
          label={text.language}
          value={language}
          onChange={(next) => preferences.setState({ language: next })}
          options={LANGUAGES.map((value) => ({ value, label: text.languages[value] }))}
        />
      </Field>
      <div className="kit-span2">
        <Field label={text.theme}>
          <div style={{ display: "flex", gap: "var(--space-3)", flexWrap: "wrap" }}>
            {SWATCHES.map(([value, back, ink]) => (
              <ThemeOption
                key={value}
                checked={theme.theme === value}
                onClick={(event) => theme.choose(value, event)}
                preview={<Swatch back={back} ink={ink} />}
              >
                {words.shell.theme[value]}
              </ThemeOption>
            ))}
          </div>
        </Field>
      </div>
      <div className="kit-set__rule" />
      <div className="kit-span2">
        <SettingRow
          title={closing}
          description={machine.tray ? note : text.noTray}
          onToggle={machine.tray ? () => tray(!closeToTray) : undefined}
          control={
            <Switch
              aria-label={closing}
              checked={machine.tray && closeToTray}
              disabled={!machine.tray}
              onChange={tray}
            />
          }
        />
      </div>
    </div>
  );
}

function Swatch({ back, ink }: { back: string; ink: string }) {
  const bar = { position: "absolute", left: 7, height: 4, borderRadius: 2, background: ink } as const;
  return (
    <span
      style={{
        width: 52,
        height: 34,
        borderRadius: 9,
        background: back,
        boxShadow: "var(--ring-hairline)",
        display: "block",
        position: "relative",
      }}
    >
      <span style={{ ...bar, right: 7, top: 9 }} />
      <span style={{ ...bar, width: 20, top: 19, opacity: 0.5 }} />
    </span>
  );
}
