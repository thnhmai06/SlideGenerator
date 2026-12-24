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
| `bun run typecheck`, `bun run lint` | Checks types and style |

The browser tests need Chromium once: `bunx playwright install chromium`.
