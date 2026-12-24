import { useEffect, useState } from "react";
import { Dialog } from "@/components/ui/dialog";
import { CreateScreen } from "@/features/create/create-screen";
import { ProgressScreen } from "@/features/progress/progress-screen";
import { ResultsScreen } from "@/features/results/results-screen";
import { useMirror, usePreferences, useWords } from "@/services/services";
import { type DialogName, shortcut, startTab, type Tab } from "./navigation";
import { Splash } from "./splash";
import { useTheme } from "./theme";
import { TopBar } from "./top-bar";

export default function App() {
  const words = useWords();
  const theme = useTheme();
  const language = usePreferences((preferences) => preferences.language);
  const runs = useMirror((mirror) => mirror.runs);
  const [tab, setTab] = useState<Tab | null>(null);
  const [dialog, setDialog] = useState<DialogName | null>(null);
  const [splash, setSplash] = useState(true);

  // Decided once: a run that ends later does not move the user to another tab.
  if (tab === null && runs) setTab(startTab(runs));
  const shown = tab ?? "create";

  useEffect(() => {
    document.documentElement.lang = language;
  }, [language]);
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      const target = shortcut(event);
      if (!target) return;
      event.preventDefault();
      if (target === "settings") setDialog("settings");
      else {
        setTab(target);
        setDialog(null);
      }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, []);

  return (
    <div className={theme.dark ? "kit-root dark" : "kit-root"}>
      <div className="kit">
        {/* Out of reach of the keyboard while a dialog is open. */}
        <div style={{ display: "contents" }} inert={dialog !== null}>
          <TopBar tab={shown} dialog={dialog} theme={theme} onTab={setTab} onDialog={setDialog} />
          <main className="kit-main">
            {shown === "create" ? <CreateScreen /> : null}
            {shown === "progress" ? <ProgressScreen /> : null}
            {shown === "results" ? <ResultsScreen /> : null}
          </main>
        </div>
        {dialog ? (
          <Dialog title={words.shell[dialog]} closeLabel={words.common.close} onDismiss={() => setDialog(null)} />
        ) : null}
      </div>
      {splash ? <Splash onEnd={() => setSplash(false)} /> : null}
    </div>
  );
}
