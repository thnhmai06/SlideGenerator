# Developer documentation

SlideFiller is two programs. The **daemon** (.NET, in `daemon/`) owns the runs, the settings and the database and makes the
presentations. The **desktop app** (Tauri and React, in `clients/desktop/`) is one client of it. They talk over a named
pipe on the same computer.

```mermaid
flowchart LR
    U[User] --> A["Desktop app<br>clients/desktop"]
    A <-->|"requests and events<br>named pipe"| D["Daemon<br>daemon/"]
    O[Your client] <--> D
    D --> F["Presentations<br>in the save folder"]
    D --> S["Data folder<br>runs, settings, logs"]
```

The guide for people who use the app is a site of its own: <https://thnhmai06.github.io/SlideFiller/>. Its source is in
[`docs/site`](../site).

## Write your own client

Start with [Make a presentation from your own program](writing-a-client.md). The full contract, with every message, event
and problem, is in [PROTOCOL.md](../../daemon/PROTOCOL.md).

## Work on SlideFiller

[CONTRIBUTING.md](../../CONTRIBUTING.md) takes you from a clone to a pull request. [Common changes](common-changes.md)
lists the places to touch for a new message, problem, setting or table column. The rules every change has to keep are in
[AGENTS.md](../../AGENTS.md), written for coding agents and valid for people too.

These pages explain how things work and why:

| Page | Read it before you change |
|---|---|
| [Architecture](architecture.md) | Anything for the first time: the ideas, the rings, problems, start and stop |
| [Workflows](workflows.md) | The queue, statuses, pausing and resuming |
| [Slide generation](generation.md) | The checks before a run, texts, pictures, where a job goes on |
| [Presentation files and workbooks](presentation-files.md) | How files are read, copied and saved |
| [Images](images.md) | Loading, cropping, face detection |
| [Messages and events](messages.md) | The server, routes, what clients are told |
| [Logs and persistence](storage.md) | The logs, the database, migrations |
| [The desktop app](desktop-app.md) | The app |
| [Releases](releases.md) | Packaging, updates, the changelog |
| [Known gaps](known-gaps.md) | Something that looks like a bug and may be a known limit |
