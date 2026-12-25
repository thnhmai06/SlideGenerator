import { useState } from "react";
import { Button } from "@/components/ui/button";
import { classNames } from "@/components/ui/class-names";
import { Disclosure } from "@/components/ui/disclosure";
import { Icon, type IconProps } from "@/components/ui/icon";
import { ProgressBar } from "@/components/ui/progress-bar";
import { Skeleton } from "@/components/ui/skeleton";
import { StatusDot, type StatusDotProps } from "@/components/ui/status-dot";
import { Switch } from "@/components/ui/switch";
import type { Release, UpdateState } from "@/daemon/contract";
import type { Words } from "@/i18n/en";
import { problemText } from "@/i18n/problem-text";
import { formatDateTime, formatDayOfRelease } from "@/lib/format";
import { useMirror, useServices, useWords } from "@/services/services";
import { type UpdateView, updateView } from "./update-view";

const GROUPS = ["added", "changed", "deprecated", "removed", "fixed", "security"] as const;

type Look = {
  tone?: "ok" | "action" | "bad";
  icon: IconProps["name"];
  dot: StatusDotProps["tone"];
  pulse?: boolean;
  title: string;
  note: string;
};

/** The whole way of an update, from the check to the restart. */
export function UpdateCard() {
  const words = useWords();
  const text = words.about;
  const { client, leaving } = useServices();
  const update = useMirror((mirror) => mirror.update);
  const auto = useMirror((mirror) => mirror.settings?.update.autoUpdate);
  const [notes, setNotes] = useState(false);
  if (!update) {
    return (
      <div className="kit-updwrap" role="status" aria-label={words.common.loading}>
        <Skeleton height={64} />
      </div>
    );
  }
  // What goes wrong comes back as `update.changed`, and a lost connection reads everything again.
  const check = () => void client.send("update.check", {}).catch(() => {});
  const download = () => void client.send("update.download", {}).catch(() => {});
  const view = updateView(update, Date.now());
  const look = lookOf(words, update, view);
  const action: Partial<Record<UpdateView, [string, () => void, "primary" | "tertiary"]>> = {
    upToDate: [text.recheck, check, "tertiary"],
    unchecked: [text.check, check, "primary"],
    checkFailed: [text.retry, check, "tertiary"],
    downloadFailed: [text.retry, download, "tertiary"],
    available: [text.update, download, "primary"],
    restart: [text.restartButton, () => void leaving.leave(true), "primary"],
  };
  const button = action[view];
  const release = view === "available" || view === "downloading" ? update.release : null;

  return (
    <div className="kit-updwrap">
      <div className={classNames("kit-upd", look.tone && `kit-upd--${look.tone}`)}>
        <span className="kit-upd__icon">
          <Icon name={look.icon} size={22} />
        </span>
        <span className="kit-upd__text">
          <span className="kit-upd__state">
            <StatusDot tone={look.dot} pulse={look.pulse} />
            <span>{look.title}</span>
          </span>
          <span className="small muted">{look.note}</span>
          {view === "downloading" && update.release ? (
            <span className="kit-upd__bar">
              <ProgressBar label={look.title} value={update.downloaded} total={update.release.size} />
            </span>
          ) : null}
        </span>
        <span className="kit-upd__act">
          {button ? (
            <Button variant={button[2]} onClick={button[1]}>
              {button[0]}
            </Button>
          ) : null}
        </span>
      </div>
      {release ? <Notes release={release} open={notes} onToggle={() => setNotes(!notes)} /> : null}
      {/* biome-ignore lint/a11y/noLabelWithoutControl: the switch is the control */}
      <label className="kit-auto">
        <Switch
          aria-label={text.autoUpdate}
          checked={auto ?? false}
          disabled={auto === undefined}
          onChange={(on) => void client.send("settings.update", { update: { autoUpdate: on } }).catch(() => {})}
        />
        <span className="kit-auto__t">
          <span>{text.autoUpdate}</span>
          <span className="small muted">{text.autoNote}</span>
        </span>
      </label>
    </div>
  );
}

function Notes({ release, open, onToggle }: { release: Release; open: boolean; onToggle: () => void }) {
  const text = useWords().about;
  return (
    <Disclosure title={text.notes} className="kit-notes" open={open} onToggle={onToggle}>
      <div className="kit-notes__body">
        {GROUPS.filter((group) => release[group].length).map((group) => (
          <div key={group} className="kit-notes__grp">
            <b>{text.groups[group]}</b>
            {/* The notes are in the language of the release. */}
            <ul className="kit-notes__list" lang="en">
              {release[group].map((note) => (
                <li key={note}>{note}</li>
              ))}
            </ul>
          </div>
        ))}
      </div>
    </Disclosure>
  );
}

const megabytes = (bytes: number) => Math.round(bytes / (1024 * 1024));

function lookOf(words: Words, { lastChecked, release, downloaded, error }: UpdateState, view: UpdateView): Look {
  const text = words.about;
  const checked = lastChecked ? text.lastCheck(formatDateTime(lastChecked)) : text.never;
  // A failure the card has no sentence for says what it is.
  const note = (known: string, type: string) => (!error || error.type === type ? known : problemText(words, error));
  const size = release ? megabytes(release.size) : 0;
  switch (view) {
    case "upToDate":
      return { tone: "ok", icon: "checkmark", dot: "success", title: text.upToDate, note: checked };
    case "unchecked":
      return { icon: "update", dot: "neutral", title: text.unchecked, note: checked };
    case "checking":
      return { icon: "update", dot: "neutral", pulse: true, title: text.checking, note: text.checkingNote };
    case "checkFailed":
      return {
        tone: "bad",
        icon: "warning",
        dot: "danger",
        title: text.checkFailed,
        note: note(text.checkFailedNote, "Update.CheckFailed"),
      };
    case "downloadFailed":
      return {
        tone: "bad",
        icon: "warning",
        dot: "danger",
        title: text.downloadFailed,
        note: note(text.downloadFailedNote, "Update.DownloadFailed"),
      };
    case "available":
      return {
        tone: "action",
        icon: "download",
        dot: "accent",
        title: text.available(release?.version ?? ""),
        note: [text.size(size), release?.date && formatDayOfRelease(release.date)].filter(Boolean).join(" · "),
      };
    case "downloading":
      return {
        tone: "action",
        icon: "download",
        dot: "accent",
        pulse: true,
        title: text.downloading,
        note: text.downloaded(megabytes(downloaded), size),
      };
    case "restart":
      return { tone: "action", icon: "update", dot: "accent", title: text.restart, note: text.restartNote };
  }
}
