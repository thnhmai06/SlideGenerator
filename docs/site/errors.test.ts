import { expect, test } from "bun:test";
import { readFileSync } from "node:fs";
import { join } from "node:path";

const read = (path: string) => readFileSync(join(import.meta.dirname, path), "utf8");
const VIETNAMESE = "i18n/vi/docusaurus-plugin-content-docs/current";
const GUIDES = { English: "docs", Vietnamese: VIETNAMESE };

/** Told by the sentence of another problem, so they share its entry. */
const SHARED: Record<string, string> = { "protocol-invalidbody": "protocol-unknownmessage" };

const problems = [...read("../../clients/desktop/src/i18n/en/problems.ts").matchAll(/^ {2}"(\w+\.\w+)": /gm)].map(
  ([, name]) => name.toLowerCase().replace(".", "-"),
);

for (const [language, folder] of Object.entries(GUIDES))
  test(`${language}: every problem of the app has an entry`, () => {
    const entries = new Set([...read(`${folder}/errors.md`).matchAll(/\{#([\w-]+)\}/g)].map(([, id]) => id));
    expect(problems.length).toBeGreaterThan(40);
    expect([...new Set(problems)].filter((name) => !entries.has(SHARED[name] ?? name))).toEqual([]);
  });

test("the Vietnamese pages have the anchors of the English ones", () => {
  const ids = (path: string) => [...read(path).matchAll(/\{#([\w-]+)\}/g)].map(([, id]) => id);
  expect(ids(`${VIETNAMESE}/errors.md`)).toEqual(expect.arrayContaining(ids("docs/errors.md")));
});
