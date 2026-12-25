<p align="center">
  <img src="assets/logo/app-logo.png" alt="SlideFiller" width="160">
</p>

<h1 align="center">SlideFiller</h1>

<p align="center">Fills a PowerPoint template with the rows of your Excel workbooks, one slide for each row.</p>

You design one slide and write placeholders such as `{{Name}}` where the text should go. SlideFiller reads your workbook, copies that slide for every row, fills in the text and places the pictures. You get one presentation for each worksheet.

It runs on your own computer and does not need Microsoft Office. It goes online only to download pictures that your workbook links to and to look for updates.

> [!IMPORTANT]
> SlideFiller is the rewrite of Slide Generator and has no release yet, so for now you need to build it from source. The last release of the old app is on the [Releases page](https://github.com/thnhmai06/SlideGenerator/releases).

## What it does

**Text.** Placeholders are filled in text boxes, tables, SmartArt and chart titles, and in the speaker notes if you ask for it. A placeholder can take its text from several columns: the first one that is not empty is used.

**Pictures.** A cell can hold a web address, a Google Drive link, or a path on your computer if you allow it. The picture is cropped to the shape of its frame, around a face or another point you choose, and keeps its own resolution. If a link does not work, the next column is tried, then a fallback picture.

**Large runs.** One run can use several workbooks and templates and make thousands of slides. You can pause it or change the order of the files while it works. A paused run goes on from the slide it had reached, also after a crash or a restart.

**Checks first.** Before anything is made you see every file the run will write, what blocks it, and what looks wrong, such as a column that the workbook does not have.

| | Formats |
|---|---|
| Workbooks | `.xlsx`, `.xls`, `.xlsb`, `.xltx`, `.csv`, `.tsv` |
| Templates | `.pptx`, `.potx` |
| Results | `.pptx`, `.ppsx` |

Files with macros are not accepted.

## Open it for the first time

There is no installer. Unpack the package where you want to keep it and open SlideFiller. It updates itself. The packages are not signed, so your system asks before it opens one:

- **Windows** says "Windows protected your PC". Choose *More info*, then *Run anyway*.
- **macOS** says the app is damaged or cannot be checked. Move it to *Applications* and run `xattr -dr com.apple.quarantine /Applications/SlideFiller.app` in the Terminal once.
- **Linux**: allow the AppImage to run with `chmod +x SlideFiller-*.AppImage`. It needs WebKitGTK 4.1, which most desktops have. On Debian and Ubuntu the package is `libwebkit2gtk-4.1-0`.

## Build it

You need the .NET 11 SDK, a GitHub token for one package feed, Bun and Rust. [CONTRIBUTING.md](CONTRIBUTING.md#set-up) explains them.

```bash
dotnet build daemon/src/SlideFiller/SlideFiller.csproj
cd clients/desktop
bun install
bun run pack
```

The package is then in `clients/desktop/release`.

The app is a client of a program without a window, the daemon, which makes the presentations. You can write your own client: they talk over a named pipe that only your user account can open. [PROTOCOL.md](daemon/PROTOCOL.md) describes every message and ends with a complete example in Python.

## Contributing

Bug reports and pull requests are welcome. Start with [CONTRIBUTING.md](CONTRIBUTING.md).

[thnhmai06](https://github.com/thnhmai06) leads and develops the project. [NAV-adsf23fd](https://github.com/NAV-adsf23fd) made the UI/UX concept.

## License

[Apache License 2.0](LICENSE)
