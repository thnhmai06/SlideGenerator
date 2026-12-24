const many = (count: number, one: string) => `${count.toLocaleString("en")} ${one}${count === 1 ? "" : "s"}`;

/** What the app says outside its window, and the question before it is left. */
export const desktop = {
  slides: (made: string) => `${made} slides…`,
  tray: { show: "Show window", hide: "Hide window", quit: "Quit" },
  hint: { title: "SlideFiller is still running", body: "Find it in the system tray. Runs go on there." },
  failed: {
    title: (worksheet: string) => `${worksheet} stopped`,
    body: (run: string, reason: string) => `${reason} The other worksheets of ${run} go on.`,
  },
  ended: {
    done: (run: string) => `${run} is finished`,
    failed: (run: string) => `${run} ended with errors`,
    body: (slides: number, files: number) => `${many(slides, "slide")} in ${many(files, "presentation")}.`,
    failures: (count: number) => `${many(count, "worksheet")} failed.`,
    warnings: (count: number) => `${many(count, "warning")} to look at.`,
  },
  update: {
    available: (version: string) => `SlideFiller ${version} is available`,
    availableBody: "Open About to download it.",
    ready: (version: string) => `SlideFiller ${version} is ready`,
    readyBody: "Restart the app to finish the update.",
  },
  leave: {
    title: (runs: number) => `Pause ${many(runs, "run")} and quit?`,
    restartTitle: (runs: number) => `Pause ${many(runs, "run")} and restart?`,
    kept: "The runs are paused. No work is lost.",
    later: "The next time you open the app, resume them in Progress.",
    confirm: "Pause and quit",
    restart: "Pause and restart",
    stopping: "Saving the work…",
    restarting: "The app restarts by itself in a moment.",
  },
};
