# The desktop app

`clients/desktop` is a Tauri 2 app. Its Rust side only does what a web page cannot: it carries the messages of the pipe as
opaque text, starts the daemon, opens files and dialogs, and draws the tray, the taskbar and the notifications. Everything
that has a meaning is TypeScript: the contract, the state, the texts and what a notification says. So it can be tested
without a window.

```
src/app/         start, top bar, tabs, `desktop.ts` (what the title, tray, taskbar and notifications say)
src/features/    create, runs (Progress and Results), settings, about; a feature never imports another
src/components/ui/  shared components, each with its stories
src/daemon/      the contract, the client, the mirror of the daemon's state
src/platform/    what is behind the page: `tauri.ts`, or a fake for stories
src/services/    what the features share: navigation, preferences, leaving
src/i18n/        en and vi, one file for each feature
```

- **The mirror** (`daemon/mirror.ts`) holds the runs, the settings and the update as the daemon tells them. It reads
  everything again after a lost connection and applies an event only when its revision is newer. Nothing guesses what the
  daemon will do.
- **No text in the code.** Every text shown is in `src/i18n`. English is the default and the source of the types, so a
  text missing in Vietnamese does not compile. A `Problem` gets its text from its name, never from `message`.
- **Large runs.** Events come in batches, components subscribe to the least they need, rows are memoised and long lists
  draw only what is visible. A run of 20,000 worksheets has to stay smooth.
- **The theme** spreads from the button with a view transition on Windows and macOS. On Linux the colours fade
  (`app/theme.ts`): a view transition can end the process of WebKitGTK, and nothing tells beforehand on which machine.
- **The save folder of a run starts empty**, and is empty again after each run. Without one nothing is compiled.
- **Quitting goes through `services/leaving.ts`**, from the tray, the window and an update. It asks nothing: it stops
  the daemon, which pauses the runs, and they can go on the next time. Quit in the Dock of macOS ends the app without the
  page, so there the Rust side tells the daemon (`Pipe::stop_daemon`).
- **A closed window hides** in the tray, and on macOS in the Dock, where the app has no tray icon. Without a tray, or with
  the setting off, closing is quitting.
- The preferences of the app are in `Settings/DesktopSettings.json` beside those of the daemon. The draft of New is in the
  storage of the web view, without passwords.
- `SLIDEFILLER_PIPE`, `SLIDEFILLER_DAEMON` and `SLIDEFILLER_USER_PATH` run the app beside the installed one.
- The content security policy is in `tauri.conf.json`. Another address the page loads from has to be added there; links
  open in the browser through `shell_open_page`, `https` only.

Tests: logic with Vitest, components as Storybook stories (which also check accessibility), and the app against a real
daemon with Playwright. In the last, `e2e/platform.ts` takes the place of Tauri in a browser. `cargo test` covers the Rust
side. The tray, the taskbar and the notifications are tried by hand.
