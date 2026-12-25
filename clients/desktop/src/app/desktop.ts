import type { Run, UpdateState } from "@/daemon/contract";
import { hasEnded, sheetsOf, totalsOf } from "@/features/runs/runs";
import { problemText } from "@/i18n/problem-text";
import { formatNumber, formatPercent } from "@/lib/format";
import type { Notice } from "@/platform/platform";
import type { Target } from "@/services/navigation";
import { type Services, wordsOf } from "@/services/services";

const NAME = "SlideFiller";
const UPDATE_TOLD = "update-told";

const isActive = ({ status }: Run) => status === "Running" || status === "Pending";

/** Keeps what lies outside the window in step with the app: title, taskbar, tray and notifications. */
export function connectDesktop({ mirror, preferences, navigation, shell, leaving, machine }: Services): void {
  const words = () => wordsOf(preferences.getState().language);

  // #region Title and taskbar

  let shown = "";
  const showProgress = () => {
    const active = (mirror.getState().runs ?? []).filter(isActive).flatMap(sheetsOf);
    const { slides, total } = totalsOf(active.filter(({ status }) => status !== "Cancelled"));
    const part = total ? slides / total : null;
    let title = NAME;
    if (active.length) {
      const made =
        part === null
          ? words().desktop.slides(formatNumber(slides))
          : `${formatNumber(slides)}/${formatNumber(total ?? 0)} (${formatPercent(part)})`;
      title = `${made} - ${NAME}`;
    }
    if (title === shown) return;
    shown = title;
    shell.setTitle(title);
    shell.setProgress(active.length ? { part } : null);
    showTray();
  };

  // #endregion

  // #region Tray and window

  let visible = true;
  let hinted = false;
  const isMac = machine.os === "macos";
  const showTray = () => {
    // On macOS the Dock takes its place.
    if (!machine.tray || isMac) return;
    const { shell: tabs, desktop } = words();
    const item = (id: "create" | "progress" | "results" | "settings" | "about") => ({ id, label: tabs[id] });
    const toggle = visible ? "hide" : "show";
    shell.setTray({
      tooltip: shown,
      groups: [
        [item("create"), item("progress"), item("results")],
        [item("settings"), item("about")],
        [{ id: toggle, label: desktop.tray[toggle] }],
        [{ id: "quit", label: desktop.tray.quit }],
      ],
    });
  };
  const setVisible = (next: boolean) => {
    if (next === visible) return;
    visible = next;
    showTray();
  };
  const show = () => {
    shell.show();
    setVisible(true);
  };
  const hide = () => {
    shell.hide();
    setVisible(false);
  };
  const open = (to: Partial<ReturnType<typeof navigation.getState>>) => {
    show();
    navigation.setState(to);
  };

  shell.listen({
    closing() {
      if (!machine.tray || !preferences.getState().closeToTray) return void leaving.leave();
      hide();
      if (hinted) return;
      hinted = true;
      const { title, body, dock } = words().desktop.hint;
      shell.notify({ id: "tray", title, body: isMac ? dock : body });
    },
    chosen(item) {
      if (item === "hide") hide();
      else if (item === "quit") void leaving.leave();
      else if (item === "create" || item === "progress" || item === "results") open({ tab: item, dialog: null });
      else if (item === "settings" || item === "about") open({ dialog: item });
      else show();
    },
    trayCame() {
      machine.tray = true;
      showTray();
    },
    opened(notice) {
      if (notice === "tray") show();
      else if (notice === "update") open({ dialog: "about" });
      else open({ target: JSON.parse(notice) as Target, dialog: null });
    },
  });

  // #endregion

  // #region Notifications

  // What happens while the user looks at the app is not news later on either.
  const notify = (notice: Notice) => {
    if (!document.hasFocus()) shell.notify(notice);
  };
  const failureTold = new Set<string>();
  const notifyRuns = (runs: Run[], before: Run[] | null) => {
    const old = new Map(before?.map((run) => [run.name, run]));
    for (const run of runs) {
      const was = old.get(run.name);
      if (was === run) continue;
      if (was && hasEnded(was) && !hasEnded(run)) failureTold.delete(run.name);
      const failed = sheetsOf(run).find(({ status }) => status === "Failed");
      const isNew = !!failed && !failureTold.has(run.name);
      if (failed) failureTold.add(run.name);
      if (!was || !isActive(was)) continue;
      if (run.status === "Complete" || run.status === "Failed") notify(endOf(run));
      else if (isActive(run) && failed && isNew) {
        const { title, body } = words().desktop.failed;
        const target: Target = { run: run.name, workbook: failed.workbook, worksheet: failed.name };
        const reason = failed.error ? problemText(words(), failed.error) : words().runs.row.failed;
        notify({ id: JSON.stringify(target), title: title(failed.name), body: body(run.name, reason) });
      }
    }
    for (const name of old.keys()) if (!runs.some((run) => run.name === name)) failureTold.delete(name);
  };
  const endOf = (run: Run): Notice => {
    const text = words().desktop.ended;
    const sheets = sheetsOf(run);
    const { slides, failed } = totalsOf(sheets);
    const files = sheets.filter(({ current }) => current > 0).length;
    const body = [
      text.body(slides, files),
      failed ? text.failures(failed) : null,
      run.warnings ? text.warnings(run.warnings) : null,
    ];
    const target: Target = { run: run.name };
    return {
      id: JSON.stringify(target),
      title: failed ? text.failed(run.name) : text.done(run.name),
      body: body.filter(Boolean).join(" "),
    };
  };
  const notifyUpdate = ({ status, release }: UpdateState) => {
    const auto = mirror.getState().settings?.update.autoUpdate ?? true;
    const isReady = status === "RestartRequired";
    if (!release || !(isReady || (status === "Available" && !auto))) return;
    if (localStorage.getItem(UPDATE_TOLD) === release.version) return;
    localStorage.setItem(UPDATE_TOLD, release.version);
    const text = words().desktop.update;
    notify({
      id: "update",
      title: isReady ? text.ready(release.version) : text.available(release.version),
      body: isReady ? text.readyBody : text.availableBody,
    });
  };

  // #endregion

  mirror.subscribe((now, before) => {
    if (now.runs !== before.runs) {
      showProgress();
      if (now.runs) notifyRuns(now.runs, before.runs);
    }
    if (now.update && now.update !== before.update) notifyUpdate(now.update);
  });
  preferences.subscribe((now, before) => {
    if (now.language === before.language) return;
    shown = "";
    showProgress();
  });
  showProgress();
}
