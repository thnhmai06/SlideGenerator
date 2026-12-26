# Contributing to SlideFiller

By taking part you agree to follow the [Code of Conduct](CODE_OF_CONDUCT.md).

## Report a bug or suggest a change

Open an [issue](https://github.com/thnhmai06/SlideFiller/issues). For a bug, write down the steps that lead to it, what you expected and what happened instead. If you can, attach a small template and workbook that show it.

The logs are in the `Logs` folder of SlideFiller's data folder: `%LOCALAPPDATA%\SlideFiller` on Windows, `~/.local/share/SlideFiller` on Linux and `~/Library/Application Support/SlideFiller` on macOS. The log of a run contains file paths, worksheet names and picture links. Read it before you post it.

For a larger change, open an issue before you write code, so we can agree on the approach.

## Set up

Everything needs the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0). The desktop app also needs [Bun](https://bun.sh) and the [prerequisites of Tauri](https://v2.tauri.app/start/prerequisites/).

```bash
git clone https://github.com/thnhmai06/SlideFiller.git
cd SlideFiller
```

### GitHub Packages

The OpenCV packages come from GitHub Packages, which asks for a login even for public packages. Create a [personal access token (classic)](https://github.com/settings/tokens) with only the `read:packages` scope and set two environment variables before you restore:

| Variable | Value |
|---|---|
| `GITHUB_USERNAME` | your GitHub user name |
| `GITHUB_TOKEN` | the token |

`dotnet` reads them from the environment and not from `.env`.

### Syncfusion (optional)

Copy `.env.example` to `.env` and fill in the keys you have:

| Variable | Value |
|---|---|
| `SYNCFUSION_LICENSE_KEY` | your Syncfusion license key, for the slide previews |
| `SYNCFUSION_API_KEY` | your API key for the Syncfusion MCP server in `.mcp.json` |

Only the slide previews use the license. Without it they carry a trial watermark and everything else works, including the tests. The build reads it from `.env` first, then from the environment. The API key is only for AI agents that use the MCP server. Never commit `.env`.

## Build and test

Run the .NET commands from `daemon/`:

```bash
dotnet build SlideFiller.slnx
dotnet test SlideFiller.slnx
dotnet run --project src/SlideFiller/SlideFiller.csproj -- serve
```

To run the tests of one project, pass its `.csproj` file to `dotnet test`. Some image tests download sample photos and are skipped when you are offline.

To try the daemon without touching your own runs and settings, set `SLIDEFILLER_USER_PATH` to an empty folder and add `--pipe my_test` to the command.

Run the commands of the desktop app from `clients/desktop/`:

```bash
bun install
bun run tauri dev
bun run typecheck
bun run lint
```

## Before you open a pull request

- Branch from `main` and open the pull request against `main`.
- Read the page about the area you change in the [developer documentation](docs/dev/README.md). [Common changes](docs/dev/common-changes.md) lists the places a new message, problem or setting has to reach.
- Keep the rules in [AGENTS.md](AGENTS.md): the dependencies between projects, the coding style and the checklist. It is written for coding agents, but it holds for everyone.
- Add a test that fails without your change.
- If you change a message, a field or an error that clients see, update [PROTOCOL.md](daemon/PROTOCOL.md) in the same commit.
- If users will notice the change, add a line under `[Unreleased]` in [CHANGELOG.md](CHANGELOG.md) and update the [user guide](docs/site/README.md) in both languages.
- Run all tests. CI tests a branch on Windows, Linux and macOS, each on x64 and ARM64.
