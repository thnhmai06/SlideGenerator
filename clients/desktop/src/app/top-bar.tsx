import { type CSSProperties, useState } from "react";
import { Icon } from "@/components/ui/icon";
import { IconButton } from "@/components/ui/icon-button";
import { LogoAnimation } from "@/components/ui/logo-animation";
import { TabPill } from "@/components/ui/tab-pill";
import { hasEnded } from "@/features/runs/runs";
import { useRuns } from "@/features/runs/runs-view";
import { formatNumber } from "@/lib/format";
import { type DialogName, type Tab, unfinished } from "@/services/navigation";
import { THEMES } from "@/services/preferences";
import { useMirror, usePreferences, useServices, useWords } from "@/services/services";
import type { useTheme } from "./theme";

const DOCS = "https://thnhmai06.github.io/SlideFiller/";

type TopBarProps = {
  tab: Tab;
  dialog: DialogName | null;
  theme: ReturnType<typeof useTheme>;
  onTab: (tab: Tab) => void;
  onDialog: (dialog: DialogName) => void;
};

export function TopBar({ tab, dialog, theme, onTab, onDialog }: TopBarProps) {
  const { shell } = useWords();
  const system = useServices().shell;
  const language = usePreferences((preferences) => preferences.language);
  const updateWaits = useMirror(({ update }) => update?.status === "Available" || update?.status === "RestartRequired");
  const nextTheme = THEMES[(THEMES.indexOf(theme.theme) + 1) % THEMES.length] ?? "system";
  return (
    <header className="kit-topbar">
      <div className="kit-topbar__brand">
        <LogoAnimation interactive width={99} delay={0} alt="SlideFiller" />
      </div>
      <nav className="kit-topbar__center" aria-label={shell.navigation}>
        <TabPill
          value={tab}
          onChange={(id) => onTab(id as Tab)}
          tabs={[
            {
              id: "create",
              title: `${shell.create} (Ctrl+1)`,
              label: shell.create,
              icon: (on) => <Icon name="add" size={16} filled={on} />,
            },
            {
              id: "progress",
              title: `${shell.progress} (Ctrl+2)`,
              label: (
                <span>
                  {shell.progress}
                  <ActiveCount />
                </span>
              ),
              icon: (on) => <Icon name="running" size={16} filled={on} />,
            },
            {
              id: "results",
              title: `${shell.results} (Ctrl+3)`,
              label: (
                <span>
                  {shell.results}
                  <FreshDot />
                </span>
              ),
              icon: (on) => <Icon name="result" size={16} filled={on} />,
            },
          ]}
        />
      </nav>
      <div className="kit-topbar__right">
        <IconButton
          className="kit-themebtn"
          label={shell.nextTheme(shell.theme[theme.theme], shell.theme[nextTheme])}
          onClick={(event) => theme.choose(nextTheme, event)}
        >
          <Icon name={`theme-${theme.theme}`} size={18} />
        </IconButton>
        <IconButton
          label={shell.docs}
          onClick={() => void system.openPage(language === "en" ? DOCS : `${DOCS}${language}/`)}
        >
          <Icon name="book-open" size={18} />
        </IconButton>
        <IconButton
          label={updateWaits ? `${shell.about} (${shell.updateWaiting})` : shell.about}
          active={dialog === "about"}
          onClick={() => onDialog("about")}
        >
          <Icon name="about" size={18} />
          {updateWaits ? <span className="kit-newdot" /> : null}
        </IconButton>
        <IconButton
          label={`${shell.settings} (Ctrl+,)`}
          active={dialog === "settings"}
          onClick={() => onDialog("settings")}
        >
          <Icon name="settings" size={18} />
        </IconButton>
      </div>
    </header>
  );
}

/** How many runs are not over. The last count stays in place while the badge shrinks away. */
function ActiveCount() {
  const count = useMirror((mirror) => mirror.runs?.filter(unfinished).length ?? 0);
  const [last, setLast] = useState(count);
  if (count > 0 && count !== last) setLast(count);
  const text = formatNumber(last);
  return (
    <span
      className={count ? "kit-count" : "kit-count is-none"}
      aria-hidden={!count}
      style={{ "--fit": `calc(${text.length}ch + 12px)` } as CSSProperties}
    >
      {text}
    </span>
  );
}

/** Marks Results while a run that ended was not opened yet. */
function FreshDot() {
  const { freshResults } = useWords().shell;
  const fresh = useRuns((view) => view.fresh);
  const held = useRuns((view) => view.held);
  const any = useMirror(
    (mirror) => !!mirror.runs?.some((run) => fresh.has(run.name) && !held.has(run.name) && hasEnded(run)),
  );
  return (
    <span
      className={any ? "kit-newdot" : "kit-newdot is-none"}
      role="img"
      aria-label={freshResults}
      aria-hidden={!any}
    />
  );
}
