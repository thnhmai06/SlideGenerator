import { useEffect, useLayoutEffect, useState } from "react";
import { useStore } from "zustand";
import { AboutDialog } from "@/features/about/about-dialog";
import { CreateScreen } from "@/features/create/create-screen";
import { ProgressScreen } from "@/features/runs/progress-screen";
import { ResultsScreen } from "@/features/runs/results-screen";
import { SettingsDialog } from "@/features/settings/settings-dialog";
import { shortcut, startTab, type Tab } from "@/services/navigation";
import { useMirror, useNavigation, usePreferences, useServices } from "@/services/services";
import { LeaveDialog } from "./leave-dialog";
import { Splash } from "./splash";
import { useTheme } from "./theme";
import { TopBar } from "./top-bar";

export default function App() {
  const theme = useTheme();
  const language = usePreferences((preferences) => preferences.language);
  const runs = useMirror((mirror) => mirror.runs);
  const { navigation, leaving } = useServices();
  const isLeaving = useStore(leaving.store, (leave) => leave !== null);
  const tab = useNavigation((now) => now.tab);
  const dialog = useNavigation((now) => now.dialog);
  const [splash, setSplash] = useState(true);

  // Decided once: a run that ends later does not move the user to another tab.
  useLayoutEffect(() => {
    if (tab === null && runs) navigation.setState({ tab: startTab(runs) });
  }, [tab, runs, navigation]);
  const shown = tab ?? "create";

  useEffect(() => {
    document.documentElement.lang = language;
  }, [language]);
  // Before the first paint: a key pressed as soon as the page shows is not lost.
  useLayoutEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      const target = shortcut(event);
      if (!target || leaving.store.getState()) return;
      event.preventDefault();
      navigation.setState(target === "settings" ? { dialog: target } : { tab: target, dialog: null });
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [navigation, leaving]);
  const close = () => navigation.setState({ dialog: null });

  return (
    <div className={theme.dark ? "kit-root dark" : "kit-root"}>
      <div className="kit">
        {/* Out of reach of the keyboard while a dialog is open. */}
        <div style={{ display: "contents" }} inert={dialog !== null || isLeaving}>
          <TopBar
            tab={shown}
            dialog={dialog}
            theme={theme}
            onTab={(tab: Tab) => navigation.setState({ tab })}
            onDialog={(dialog) => navigation.setState({ dialog })}
          />
          <main className="kit-main">
            {shown === "create" ? <CreateScreen /> : null}
            {shown === "progress" ? <ProgressScreen /> : null}
            {shown === "results" ? <ResultsScreen /> : null}
          </main>
        </div>
        <div style={{ display: "contents" }} inert={isLeaving}>
          {dialog === "settings" ? <SettingsDialog theme={theme} onDismiss={close} /> : null}
          {dialog === "about" ? <AboutDialog onDismiss={close} /> : null}
        </div>
        <LeaveDialog />
      </div>
      {splash ? <Splash onEnd={() => setSplash(false)} /> : null}
    </div>
  );
}
