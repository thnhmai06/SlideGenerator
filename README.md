<div align="center">

<img src="assets/logo/app-icon.png" alt="SlideFiller" width="170">

# SlideFiller

**A tool to automatically create presentations in bulk from templates.**

[![CI](https://img.shields.io/github/actions/workflow/status/thnhmai06/SlideFiller/ci.yml?branch=develop&label=CI&style=flat&labelColor=111B61)](https://github.com/thnhmai06/SlideFiller/actions/workflows/ci.yml)
[![CodeQL](https://img.shields.io/github/actions/workflow/status/thnhmai06/SlideFiller/codeql.yml?branch=develop&label=CodeQL&style=flat&labelColor=111B61)](https://github.com/thnhmai06/SlideFiller/actions/workflows/codeql.yml)
[![CodeFactor](https://img.shields.io/codefactor/grade/github/thnhmai06/SlideFiller?style=flat&labelColor=111B61&color=1E90FF&label=CodeFactor)](https://www.codefactor.io/repository/github/thnhmai06/SlideFiller)
[![Lines of code](https://img.shields.io/endpoint?url=https://ghloc.vercel.app/api/thnhmai06/SlideFiller/badge%3Ffilter=.cs$,.ts$,.tsx$,.rs$,.css$,.html$%26format=human&style=flat&labelColor=111B61&color=1E90FF)](https://ghloc.vercel.app/thnhmai06/SlideFiller)
[![Last commit](https://img.shields.io/github/last-commit/thnhmai06/SlideFiller/develop?style=flat&labelColor=111B61&color=1E90FF)](https://github.com/thnhmai06/SlideFiller/commits/develop)

[![Latest release](https://img.shields.io/github/v/release/thnhmai06/SlideFiller?style=flat&labelColor=111B61&color=1E90FF)](https://github.com/thnhmai06/SlideFiller/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/thnhmai06/SlideFiller/total?style=flat&labelColor=111B61&color=1E90FF)](https://github.com/thnhmai06/SlideFiller/releases/latest)
[![Stars](https://img.shields.io/github/stars/thnhmai06/SlideFiller?style=flat&labelColor=111B61&color=1E90FF)](https://github.com/thnhmai06/SlideFiller/stargazers)
[![License](https://img.shields.io/github/license/thnhmai06/SlideFiller?style=flat&labelColor=111B61&color=1E90FF)](LICENSE)

[![Sponsor on GitHub](https://img.shields.io/badge/Sponsor-GitHub-EA4AAA?style=flat&labelColor=111B61&logo=githubsponsors&logoColor=white)](https://github.com/sponsors/thnhmai06)
[![Support on Ko-fi](https://img.shields.io/badge/Support-Ko--fi-FF5E5B?style=flat&labelColor=111B61&logo=kofi&logoColor=white)](https://ko-fi.com/thnhmai06)

</div>

**SlideFiller** reads your workbook, copies your template slide for every row, fills in the text and places the pictures. You get one presentation for each worksheet, with one slide for each row of data.

You design one slide and write placeholders such as `{{Name}}` where the text should go. Placeholders use [Mustache](https://mustache.github.io/mustache.5.html) syntax, so design your template with that pattern.

<table>
  <tr>
    <th width="33%">Your template</th>
    <th width="33%">Row 1</th>
    <th width="33%">Row 2</th>
  </tr>
  <tr>
    <td><img src="assets/readme/template-1.png" alt="A team card slide with the placeholders Name, Role, City and Email, and an empty picture"></td>
    <td><img src="assets/readme/result-1.png" alt="The team card filled in for Laura Bennett"></td>
    <td><img src="assets/readme/result-2.png" alt="The team card filled in for Daniel Hughes"></td>
  </tr>
</table>

💻 **Cross-platform:** Windows, macOS and Linux.

🌐 **Languages:** English, Vietnamese.

It runs on **your own computer and does not need Microsoft Office**. It goes online only to download pictures that your workbook links to and to look for updates.

## ✨ What it does

- ✏️ **Fills text** with [Mustache](https://mustache.github.io/mustache.5.html) placeholders, in text boxes, tables, SmartArt, charts and speaker notes.
- 🖼️ **Places pictures** from web links, Google Drive or your computer, cropped around a face or a point you choose.
- 📦 **Handles large runs** of thousands of slides from several workbooks. You can pause or reorder them at any time.
- 🛟 **Survives crashes.** If the app is closed suddenly, open it again and resume: the slides already saved stay, and the run goes on where it stopped.
- ✅ **Checks first.** Before anything is made, you see what blocks the run and what looks wrong.

### 🧩 Mustache syntax

See the [Mustache manual](https://mustache.github.io/mustache.5.html) for more on each pattern. Partials and delimiter changes do not work here.

| Write | To get |
|---|---|
| `{{Name}}` | the value |
| `{{#Tags}}…{{/Tags}}` | a block, repeated for each item |
| `{{^Tags}}…{{/Tags}}` | a block when there is no value |
| `{{.}}` | the current item |
| `{{Person.City}}` | a JSON field |
| `{{!note}}` | nothing: a comment |

### 📁 Supported files

| | Formats |
|---|---|
| Workbooks | `.xlsx`, `.xls`, `.xlsb`, `.xltx`, `.csv`, `.tsv` |
| Presentations (template) | `.pptx`, `.potx` |
| Presentations (result) | `.pptx`, `.ppsx` |

Files with macros are not accepted.

<table>
  <tr>
    <td rowspan="2" width="54%"><img src="assets/readme/new.png" alt="The New tab, with the picture column and crops of a picture shape"></td>
    <td width="46%"><img src="assets/readme/progress.png" alt="The Progress tab, down to the log of one row"></td>
  </tr>
  <tr>
    <td><img src="assets/readme/results.png" alt="The Results tab, with three finished runs"></td>
  </tr>
</table>

## 🚀 Getting started

### 📥 Download and run

**1. Download** the file for your system, from the table or from the [Releases page](https://github.com/thnhmai06/SlideFiller/releases/latest).

| System | Intel / AMD (x64) | ARM64 |
|---|---|---|
| 🪟 Windows | [![x64 .zip](https://img.shields.io/badge/Download-x64%20.zip-0078D4?style=for-the-badge)](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-win-x64-Portable.zip) | [![arm64 .zip](https://img.shields.io/badge/Download-arm64%20.zip-0078D4?style=for-the-badge)](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-win-arm64-Portable.zip) |
| 🍎 macOS | [![Intel .zip](https://img.shields.io/badge/Download-Intel%20.zip-111111?style=for-the-badge&logo=apple&logoColor=white)](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-osx-x64-Portable.zip) | [![Apple silicon .zip](https://img.shields.io/badge/Download-Apple%20silicon%20.zip-111111?style=for-the-badge&logo=apple&logoColor=white)](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-osx-arm64-Portable.zip) |
| 🐧 Linux | [![x64 .AppImage](https://img.shields.io/badge/Download-x64%20.AppImage-E95420?style=for-the-badge&logo=linux&logoColor=white)](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-linux-x64.AppImage) | [![arm64 .AppImage](https://img.shields.io/badge/Download-arm64%20.AppImage-E95420?style=for-the-badge&logo=linux&logoColor=white)](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-linux-arm64.AppImage) |

On a Mac, choose *Apple silicon* for an M-series chip.

**2. Install.** There is no installer: unpack the package where you want to keep it and open **SlideFiller**. The first time, your system may [ask before it opens it](#-opening-an-unsigned-package).

**3. Update.** SlideFiller updates itself.

### 🔓 Opening an unsigned package

The packages are not signed, so your system asks before it opens one:

- 🪟 **Windows** says "Windows protected your PC". Choose *More info*, then *Run anyway*.
- 🍎 **macOS** says the app is damaged or cannot be checked. Move it to *Applications* and run `xattr -dr com.apple.quarantine /Applications/SlideFiller.app` in the Terminal once.
- 🐧 **Linux**: allow the AppImage to run with `chmod +x SlideFiller-*.AppImage`. It needs WebKitGTK 4.1, which most desktops have. On Debian and Ubuntu the package is `libwebkit2gtk-4.1-0`.

### 🛠️ Build it from source

You need the .NET 11 SDK, a GitHub token for one package feed, Bun and Rust. [CONTRIBUTING.md](CONTRIBUTING.md#set-up) explains them.

```bash
dotnet build daemon/src/SlideFiller/SlideFiller.csproj
cd clients/desktop
bun install
bun run pack
```

The package is then in `clients/desktop/release`.

The app is a client of a program without a window, the daemon, which makes the presentations. You can write your own client: they talk over a named pipe that only your user account can open. [PROTOCOL.md](daemon/PROTOCOL.md) describes every message and ends with a complete example in Python.

## 💙 Support

<table>
  <tr>
    <td>
      <p><b>SlideFiller</b> is free and open-source software, built to make creating and filling presentations in bulk simple, convenient and fast.</p>
      <p>If <b>SlideFiller</b> helps you, your support keeps the project going: development, bug fixes and new features.</p>
      <p>Every contribution, big or small, is appreciated. Thank you for being with <b>SlideFiller</b>! 💙</p>
      <p align="right"><i>- Mai Thành, author of <b>SlideFiller</b> -</i></p>
      <p>Click the blue heart to support on 💖 <a href="https://github.com/sponsors/thnhmai06">GitHub Sponsors</a>, or use ☕ <a href="https://ko-fi.com/thnhmai06">Ko-fi</a>.</p>
    </td>
    <td width="180" align="center">
      <a href="https://github.com/sponsors/thnhmai06"><img src="assets/readme/heart.svg" width="130" alt="Support SlideFiller"></a>
    </td>
  </tr>
</table>

Bug reports and pull requests are welcome too. Start with [CONTRIBUTING.md](CONTRIBUTING.md).

## 🙌 Credits

| [<img src="https://github.com/thnhmai06.png" width="100" alt=""><br><sub>**Mai Thành**</sub><br><sub><i>@thnhmai06</i></sub>](https://github.com/thnhmai06) | [<img src="https://github.com/NAV-adsf23fd.png" width="100" alt=""><br><sub>**Nguyễn Hoàng Văn**</sub><br><sub><i>@NAV-adsf23fd</i></sub>](https://github.com/NAV-adsf23fd) | [<img src="https://github.com/Hair-Nguyeenx.png" width="100" alt=""><br><sub>**Hải Nguyễn**</sub><br><sub><i>@Hair-Nguyeenx</i></sub>](https://github.com/Hair-Nguyeenx) |
|:---:|:---:|:---:|
| <span title="Creator">👑</span> <span title="Designer">🎨</span> <span title="Developer">💻</span> | <span title="Designer">🎨</span> | <span title="Developer">💻</span> |

## 📄 License

Copyright © 2027 Mai Thành. Licensed under the [Apache License 2.0](LICENSE).

## ⭐ Star history

<a href="https://www.star-history.com/#thnhmai06/SlideFiller&Date">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/svg?repos=thnhmai06/SlideFiller&type=Date&theme=dark">
    <img alt="Star history chart" src="https://api.star-history.com/svg?repos=thnhmai06/SlideFiller&type=Date">
  </picture>
</a>
