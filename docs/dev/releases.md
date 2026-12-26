# Releases

There is no installer: the app is one portable package with the daemon in the
folder `daemon/`, because both programs are called `SlideFiller`. The data is never stored beside the program, because an
update replaces that folder. The packages are not signed.

`bun run pack` in `clients/desktop` makes the package of the system it runs on, with Velopack. The channel of the updates
is the name of the system, such as `linux-x64`. `package.yml` runs it for all six systems, for a release or when it
is started by hand, never on a push. Start it after a change of a library, of the build of the daemon or of the packaging.
`release.yml` puts the packages in a draft release when it is started by hand, and adds them to a release that is published
without. GitHub shows the buttons for both only once the files are on the default branch.

The daemon is published trimmed (`SlideFiller.csproj`): the package is about a tenth smaller. Trimming loses the machine code of
.NET, so all but the large libraries is compiled again (`PublishReadyToRun`), which makes the start faster than uncut. Only .NET and the libraries
that say they allow it are cut (`TrimMode` is `partial`), and what only reflection uses can be cut by mistake, which shows
when it is called and not when it is built. So `pack` runs `e2e/package.spec.ts` against the daemon it is about to pack. Work
with a new library or a new file format belongs in that test. `SLIDEFILLER_DAEMON` runs any e2e test against such a daemon.

To release a version: raise it in `tauri.conf.json`, `Cargo.toml`, `package.json` and `SlideFiller.csproj` (`pack.ts`
refuses when the first and the last differ), give its section in `CHANGELOG.md` its number, start `release.yml`, and publish
the draft.

`CHANGELOG.md` follows Keep a Changelog and is the source of the release notes. Changes a user notices go under
`[Unreleased]` in the same pull request. `scripts/notes.ts` cuts out the section of the version, or `[Unreleased]` when it
has none, and puts a line `Date: yyyy-MM-dd` before it, which `ReleaseNotes` in `Domain.Updates` reads. The build gets the
same date as `RELEASE_DATE`, which `AppRelease` reads. A build that Velopack did not package has no updates: `update.*`
always says `Idle`.

The daemon downloads an update and the app installs it, when it starts and no daemon runs: installing replaces the files
of the daemon too. The restart in About therefore waits for the lock of the daemon.
