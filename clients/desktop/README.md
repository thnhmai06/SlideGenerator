# SlideFiller desktop

The app people open: Tauri 2, React and TypeScript. It shows what the daemon says and sends what the user does. The
contract is [`daemon/PROTOCOL.md`](../../daemon/PROTOCOL.md).

## Commands

Run them in this folder with [Bun](https://bun.sh).

| Command | What it does |
|---|---|
| `bun run tauri dev` | Runs the app |
| `bun run storybook` | Shows every component with its states |
| `bun run test:unit` | Tests the logic |
| `bun run test:stories` | Tests the components in a browser, accessibility included |
| `bun run test:e2e` | Tests the app against a real daemon |
| `bun run pack` | Makes the package of this system, daemon included, in `release/` |
| `bun run typecheck`, `bun run lint` | Checks types and style |

For `tauri dev` and the tests against the daemon, build it first and name it: `SLIDEFILLER_DAEMON=<path of the program>`. On
Linux, `pack` needs `mksquashfs` (package `squashfs-tools`).

The browser tests need Chromium once: `bunx playwright install chromium`.
