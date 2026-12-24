import { useEffect, useLayoutEffect, useMemo, useRef, useState } from "react";
import { useStore } from "zustand";
import { Button } from "@/components/ui/button";
import { classNames } from "@/components/ui/class-names";
import { ConfirmDialog } from "@/components/ui/confirm-dialog";
import { Dialog } from "@/components/ui/dialog";
import { Icon } from "@/components/ui/icon";
import { isStill } from "@/components/ui/motion";
import { Notice } from "@/components/ui/notice";
import { Skeleton } from "@/components/ui/skeleton";
import { StatusDot } from "@/components/ui/status-dot";
import { ProblemError } from "@/daemon/client";
import type { Problem, Settings } from "@/daemon/contract";
import { problemText } from "@/i18n/problem-text";
import { useMirror, useServices, useWords } from "@/services/services";
import { Appearance, type ThemeChoice } from "./appearance";
import { Diagnostics, Network, Performance, Preview } from "./daemon-settings";
import type { Form } from "./fields";
import {
  changedElsewhere,
  draftOf,
  edit,
  flatten,
  NO_DRAFT,
  nest,
  ready,
  toDefaults,
  type Values,
} from "./settings-draft";

const CATEGORIES = [
  { id: "appearance", icon: "theme-light" },
  { id: "network", icon: "globe", sections: ["retry", "download", "proxy"] },
  { id: "performance", icon: "running" },
  { id: "preview", icon: "image" },
  { id: "diagnostics", icon: "code", apart: true, sections: ["folders", "logs"] },
] as const;
type Category = (typeof CATEGORIES)[number];
/** The name a section has on the page. */
const ANCHOR = { retry: "retry", download: "download", proxy: "proxy", folders: "folders", logs: "logbox" } as const;
const NONE: ReadonlySet<string> = new Set();

export function SettingsDialog({ theme, onDismiss }: { theme: ThemeChoice; onDismiss: () => void }) {
  const words = useWords();
  const text = words.settings;
  const { client, mirror } = useServices();
  const settings = useMirror((now) => now.settings);
  const saved = useMemo(() => (settings ? flatten(settings) : null), [settings]);
  const store = draftOf(mirror);
  const draft = useStore(store);
  const values = useMemo(() => saved && { ...saved, ...draft.edits }, [saved, draft]);
  const dirty = saved ? Object.keys(draft.edits).filter((key) => draft.edits[key] !== saved[key]) : [];
  const defaults = useDefaults(settings !== null);

  const [category, setCategory] = useState<Category>(CATEGORIES[0]);
  const [section, setSection] = useState<string>();
  const [jump, setJump] = useState<{ to?: string }>({});
  const [confirming, setConfirming] = useState<"close" | "reset" | "discard" | null>(null);
  const [failure, setFailure] = useState<Problem | "offline" | null>(null);
  const [refused, setRefused] = useState(NONE);
  const [busy, setBusy] = useState(false);

  const scroll = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    const box = scroll.current;
    if (!box) return;
    if (!jump.to) box.scrollTop = 0;
    else
      box
        .querySelector(`[data-sec="${jump.to}"]`)
        ?.scrollIntoView({ behavior: isStill() ? "auto" : "smooth", block: "start" });
  }, [jump]);
  const open = (next: Category, to?: string) => {
    setCategory(next);
    setSection(to);
    setJump({ to });
  };
  /** The section at the top of what is in sight, or the last one at the end. */
  const spy = () => {
    const box = scroll.current;
    const heads = [...(box?.querySelectorAll<HTMLElement>("[data-sec]") ?? [])];
    if (!box || !heads.length) return;
    const top = box.getBoundingClientRect().top;
    const atEnd = box.scrollTop + box.clientHeight >= box.scrollHeight - 4;
    const passed = heads.findLast((head) => head.getBoundingClientRect().top - top < 80);
    setSection((atEnd ? heads.at(-1) : (passed ?? heads[0]))?.dataset.sec);
  };

  /** Sends what changed. `false`: the daemon did not take it, and the dialog says why. */
  const send = async (changes: Values) => {
    setBusy(true);
    setFailure(null);
    setRefused(NONE);
    try {
      if (Object.keys(changes).length) await client.send("settings.update", nest(changes));
      return true;
    } catch (error) {
      const problem = error instanceof ProblemError ? error.problem : null;
      setFailure(problem ?? "offline");
      if (problem?.type === "Settings.OutOfRange") {
        const { fields } = problem as Problem & { fields: string[] };
        setRefused(new Set(fields));
        const at = CATEGORIES.find(({ id }) => fields[0]?.startsWith(`${id}.`));
        if (at) open(at);
      }
      return false;
    } finally {
      setBusy(false);
    }
  };
  const save = () => {
    const next = ready(store.getState());
    store.setState(next, true);
    return send(next.edits);
  };
  const discard = () => {
    store.setState(NO_DRAFT, true);
    setFailure(null);
    setRefused(NONE);
  };
  const reset = async () => {
    if (saved && defaults && (await send(toDefaults(saved, defaults)))) discard();
  };
  const close = () => (dirty.length ? setConfirming("close") : onDismiss());
  const back = () => setConfirming(null);

  const form: Form | null = values && {
    values,
    edits: draft.edits,
    refused,
    set: (key, value) => {
      if (!saved) return;
      store.setState(edit(store.getState(), saved, key, value), true);
      if (refused.has(key)) setRefused(new Set([...refused].filter((field) => field !== key)));
    },
  };
  const atDefaults = !values || !defaults || !Object.keys(toDefaults(values, defaults)).length;
  const sections: readonly (keyof typeof ANCHOR)[] = "sections" in category ? category.sections : [];
  const current = section ?? (sections[0] && ANCHOR[sections[0]]);

  return (
    <>
      {/* Out of reach of the keyboard while it asks something. */}
      <div style={{ display: "contents" }} inert={confirming !== null}>
        <Dialog
          title={words.shell.settings}
          closeLabel={words.common.close}
          variant="settings"
          body={false}
          onDismiss={close}
          bar={
            <>
              <span style={{ flex: 1 }} />
              <Button variant="tertiary" disabled={atDefaults || busy} onClick={() => setConfirming("reset")}>
                <Icon name="refresh" size={14} /> <span>{text.reset}</span>
              </Button>
              <Button variant="tertiary" disabled={!dirty.length || busy} onClick={() => setConfirming("discard")}>
                {text.discard}
              </Button>
              <Button variant="primary" disabled={!dirty.length || busy} onClick={save}>
                {text.save}
              </Button>
            </>
          }
        >
          <div className="kit-set">
            <nav className="kit-set__rail" aria-label={text.categories}>
              {CATEGORIES.map((item) => {
                const on = item === category;
                return (
                  <div key={item.id} style={{ display: "contents" }}>
                    {"apart" in item ? <hr className="kit-set__sep" /> : null}
                    <button
                      type="button"
                      aria-current={on ? "page" : undefined}
                      className={classNames("kit-set__railitem", on && "is-active")}
                      onClick={() => open(item)}
                    >
                      <Icon name={item.icon} size={16} filled={on} />
                      <span>{text[item.id]}</span>
                      {dirty.some((key) => key.startsWith(`${item.id}.`)) ? (
                        <StatusDot tone="warning" title={text.unsavedGroup} />
                      ) : null}
                    </button>
                    {"sections" in item && on ? (
                      // biome-ignore lint/a11y/useSemanticElements: a fieldset is for form controls
                      <div className="kit-set__tree" role="group" aria-label={text[item.id]}>
                        {item.sections.map((name) => (
                          <button
                            key={name}
                            type="button"
                            className={classNames("kit-set__treeitem", current === ANCHOR[name] && "is-active")}
                            aria-current={current === ANCHOR[name] ? "location" : undefined}
                            onClick={() => open(item, ANCHOR[name])}
                          >
                            {text[name]}
                          </button>
                        ))}
                      </div>
                    ) : null}
                  </div>
                );
              })}
            </nav>
            <div className="kit-set__pane">
              <div className="kit-set__scroll" ref={scroll} onScroll={sections.length ? spy : undefined}>
                <div className="kit-set__sechead">
                  <h3>{text[category.id]}</h3>
                </div>
                {dirty.length && saved && changedElsewhere(draft, saved) ? (
                  <Notice tone="warn">{text.elsewhere}</Notice>
                ) : null}
                {failure ? (
                  <Notice tone="danger">{failure === "offline" ? text.notSaved : problemText(words, failure)}</Notice>
                ) : null}
                {category.id === "appearance" ? (
                  <Appearance theme={theme} />
                ) : category.id === "diagnostics" ? (
                  <Diagnostics />
                ) : !form ? (
                  <div role="status" aria-label={words.common.loading}>
                    <Skeleton height={32} style={{ marginBottom: 12 }} />
                    <Skeleton height={32} />
                  </div>
                ) : category.id === "network" ? (
                  <Network form={form} />
                ) : category.id === "performance" ? (
                  <Performance form={form} />
                ) : (
                  <Preview form={form} />
                )}
              </div>
            </div>
          </div>
        </Dialog>
      </div>
      {confirming === "close" ? (
        <Dialog
          title={text.saveTitle}
          closeLabel={words.common.close}
          icon={<Icon name="warning" size={20} />}
          onDismiss={back}
          actions={
            <>
              <Button
                variant="tertiary"
                onClick={() => {
                  discard();
                  onDismiss();
                }}
              >
                {text.discard}
              </Button>
              <Button
                variant="primary"
                onClick={async () => {
                  back();
                  if (await save()) onDismiss();
                }}
              >
                {text.save}
              </Button>
            </>
          }
        >
          <div className="sg-confirm">
            <p>{text.unsavedCount(dirty.length)}</p>
          </div>
        </Dialog>
      ) : null}
      {confirming === "reset" ? (
        <ConfirmDialog
          title={text.resetTitle}
          closeLabel={words.common.close}
          icon={<Icon name="arrow-reset" size={20} />}
          confirmLabel={text.resetConfirm}
          cancelLabel={text.resetCancel}
          onConfirm={() => {
            back();
            void reset();
          }}
          onCancel={back}
        >
          <p>{text.resetText}</p>
        </ConfirmDialog>
      ) : null}
      {confirming === "discard" ? (
        <ConfirmDialog
          title={text.discardTitle}
          closeLabel={words.common.close}
          icon={<Icon name="delete" size={20} />}
          confirmLabel={text.discard}
          cancelLabel={text.discardCancel}
          onConfirm={() => {
            back();
            discard();
          }}
          onCancel={back}
        >
          <p>{text.discardText}</p>
        </ConfirmDialog>
      ) : null}
    </>
  );
}

/** The defaults, read once there is a daemon to ask. */
function useDefaults(connected: boolean): Values | null {
  const { client } = useServices();
  const [defaults, setDefaults] = useState<Values | null>(null);
  useEffect(() => {
    if (!connected) return;
    client.send("settings.getDefaults", {}).then(
      (read: Settings) => setDefaults(flatten(read)),
      () => {}, // the button that needs them stays off
    );
  }, [client, connected]);
  return defaults;
}
