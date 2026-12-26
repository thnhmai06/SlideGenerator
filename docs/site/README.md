# The user guide

The guide for people who use the app, in English and Vietnamese, made with [Docusaurus](https://docusaurus.io). A push to
`main` publishes it to <https://thnhmai06.github.io/SlideFiller/>. The app opens `/` or `/vi/`, by its language.

| Path | What it holds |
|---|---|
| `docs/` | The English pages |
| `i18n/vi/docusaurus-plugin-content-docs/current/` | The same pages in Vietnamese, with the same file names |
| `sidebars.ts` | The order of the pages |
| `static/samples/` | The files of the first tutorial. The workbooks link to the pictures on the published site |
| `static/img/` | The pictures of the app, taken by a script |

## Commands

Run them in this folder with [Bun](https://bun.sh).

| Command | What it does |
|---|---|
| `bun install` | Installs the packages |
| `bun run start`, `bun run start:vi` | Shows one language and follows your changes |
| `bun run build` | Builds both languages. A broken link, anchor or picture stops it |
| `bun run serve` | Shows what was built, with the language menu and the search |
| `bun run test` | Checks that every problem of the app is explained in both languages, and that the region types have the descriptions and links of the app |

## Writing

Change both languages in the same commit. Use the words the app uses: they are in `clients/desktop/src/i18n`. A Vietnamese
heading carries the id of the English one, such as `{#crops}`, so that links work in both.

The title of a page is its name in the sidebar, and the pages of **New**, **Progress** and **Results** are named after the
tabs and steps of the app. They go through every part of the screen; what is the same in **Results** as in **Progress** is
only linked. What a workbook or template has to look like is in **Preparation**. Prefer nouns to verbs in headings: "Removal", not "Remove the app".

## Taking the pictures again

Build the daemon, then run this in `clients/desktop`:

```bash
bun run shots
```

It sets up and starts a real run in both languages and writes to `static/img/`. It needs the network, because the sample
workbooks link to the published site. `GUIDE_SAMPLES` names another folder with the sample files. Without a Syncfusion key
the previews of slides carry a watermark; see [CONTRIBUTING.md](../../CONTRIBUTING.md#syncfusion-optional).
