import { expect, test } from "bun:test";
import { readFileSync } from "node:fs";
import { join } from "node:path";

const read = (path: string) => readFileSync(join(import.meta.dirname, path), "utf8");
const GUIDES = { English: "docs", Vietnamese: "i18n/vi/docusaurus-plugin-content-docs/current" };

const app = read("../../clients/desktop/src/features/create/crop-editor.tsx");
const smartcrop = app.match(/SMARTCROP = "(.+)"/)?.[1];
const links = [...app.matchAll(/^ {2}(\w+): "(L\d+-L\d+)",/gm)].map(([, type, lines]) => [type, smartcrop + lines]);

for (const [language, folder] of Object.entries(GUIDES))
  test(`${language}: every region type links to the code the app links to`, () => {
    const rows = [...read(`${folder}/pictures.md`).matchAll(/^\| \*\*(\w+)\*\* \|.*\]\((https:.+smartcrop.+)\) \|$/gm)];
    expect(links).toHaveLength(5);
    expect(rows.map(([, type, link]) => [type, link])).toEqual(links);
  });
