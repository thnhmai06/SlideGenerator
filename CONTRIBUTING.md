# Contributing to SlideFiller

By taking part you agree to follow the [Code of Conduct](CODE_OF_CONDUCT.md).

## Report a bug or suggest a change

Open an [issue](https://github.com/thnhmai06/SlideGenerator/issues). For a bug, write down the steps that lead to it, what you expected and what happened instead. If you can, attach a small template and workbook that show it.

The logs are in the `Logs` folder of SlideFiller's data folder: `%LOCALAPPDATA%\SlideFiller` on Windows, `~/.local/share/SlideFiller` on Linux and `~/Library/Application Support/SlideFiller` on macOS. The log of a run contains file paths, worksheet names and picture links. Read it before you post it.

For a larger change, open an issue before you write code, so we can agree on the approach.

## Set up

Everything needs the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0). The desktop app also needs [Bun](https://bun.sh) and the [prerequisites of Tauri](https://v2.tauri.app/start/prerequisites/).

```bash
git clone https://github.com/thnhmai06/SlideGenerator.git
cd SlideGenerator
```

### GitHub Packages

The OpenCV packages come from GitHub Packages, which asks for a login even for public packages. Create a [personal access token (classic)](https://github.com/settings/tokens) with only the `read:packages` scope and set two environment variables before you restore:

| Variable | Value |
|---|---|
| `GITHUB_USERNAME` | your GitHub user name |
| `GITHUB_TOKEN` | the token |

`dotnet` reads them from the environment and not from `.env`.

### Syncfusion license (optional)

Only the slide previews use Syncfusion. Without a key they carry a trial watermark and everything else works, including the tests. If you have a key, copy `.env.example` to `.env` and fill in `SYNCFUSION_LICENSE_KEY`. Never commit `.env`.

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

- Branch from `develop` and open the pull request against `develop`.
- Read [AGENTS.md](AGENTS.md). It is written for coding agents, but it is also the description of the architecture, the coding style and the rules that must stay true.
- Add a test that fails without your change.
- If you change a message, a field or an error that clients see, update [PROTOCOL.md](daemon/PROTOCOL.md) in the same commit.
- If users will notice the change, add a line under `[Unreleased]` in [CHANGELOG.md](CHANGELOG.md).
- Run all tests. CI tests a branch on Windows and Linux x64, and on macOS and ARM64 as well once it is merged.
