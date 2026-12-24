import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import ts from "typescript";
import { expect, test } from "vitest";

const FIXTURES = "../../../../daemon/tests/fixtures/protocol/";
const CONTRACT = fileURLToPath(new URL("./contract.ts", import.meta.url));

type Examples = Record<string, unknown>;

function read(file: string): Examples {
  return JSON.parse(readFileSync(new URL(FIXTURES + file, import.meta.url), "utf8"));
}

/** The daemon names a second example of one message "run.reorder (to the end)". */
const nameOf = (example: string) => example.replace(/ \(.*\)$/, "");

/** An object literal per name, so the compiler refuses a missing and an unknown field alike. */
function constants(type: string, examples: Examples): string {
  return Object.entries(examples)
    .map(([key, value], i) => {
      const at = JSON.stringify(nameOf(key));
      return `export const ${type}${i}: ${type}[${at}] = ${JSON.stringify(value)};`;
    })
    .join("\n");
}

/** Both sides must know the same names. */
function sameNames(type: string, examples: Examples): string {
  const names = [...new Set(Object.keys(examples).map(nameOf))].map((n) => JSON.stringify(n)).join(" | ");
  return `export const ${type}Names: [Same<keyof ${type}, ${names}>] = [true];`;
}

function diagnose(source: string): string[] {
  const file = CONTRACT.replace("contract.ts", "contract.examples.ts");
  const options: ts.CompilerOptions = {
    strict: true,
    noEmit: true,
    skipLibCheck: true,
    target: ts.ScriptTarget.ES2022,
    module: ts.ModuleKind.ESNext,
    moduleResolution: ts.ModuleResolutionKind.Bundler,
    types: [],
  };
  const host = ts.createCompilerHost(options);
  const { getSourceFile, fileExists } = host;
  host.fileExists = (name) => name === file || fileExists(name);
  host.getSourceFile = (name, version) =>
    name === file ? ts.createSourceFile(name, source, version) : getSourceFile(name, version);
  const program = ts.createProgram([file], options, host);
  return ts.getPreEmitDiagnostics(program).map((d) => {
    const at = d.file?.getLineAndCharacterOfPosition(d.start ?? 0).line ?? 0;
    return `${ts.flattenDiagnosticMessageText(d.messageText, "\n")} <- ${source.split("\n")[at]}`;
  });
}

const HEAD = `import type { Contents, Crop, Events, LogLine, Problems, Replies, Requests, RowFilter, SystemLine } from "./contract";
type Same<A, B> = [A] extends [B] ? ([B] extends [A] ? true : never) : never;`;

test("contract_everyExampleOfTheDaemon_fitsTheTypes", () => {
  const events = read("events.json");
  const requests = read("requests.json");
  const replies = read("replies.json");
  const problems = read("problems.json");
  const contents = read("contents.json");
  const lines = Object.entries(read("log-lines.json")).map(
    ([key, value], i) => `export const line${i}: ${nameOf(key)} = ${JSON.stringify(value)};`,
  );

  const source = [
    HEAD,
    constants("Events", events),
    sameNames("Events", events),
    constants("Requests", requests),
    sameNames("Requests", requests),
    constants("Replies", replies),
    sameNames("Replies", replies),
    constants("Problems", problems),
    sameNames("Problems", problems),
    constants("Contents", contents),
    sameNames("Contents", contents),
    ...lines,
    `export const crops: Crop[] = ${JSON.stringify(Object.values(read("crops.json")))};`,
    `export const filters: RowFilter[] = ${JSON.stringify(Object.values(read("row-filters.json")))};`,
  ].join("\n");

  expect(diagnose(source)).toEqual([]);
});

test("contract_aFieldTheTypesDoNotKnow_isReported", () => {
  const source = `${HEAD}\nexport const wrong: Events["run.deleted"] = { revision: 1, run: "a", timestamp: "", extra: 1 };`;

  expect(diagnose(source).join()).toContain("extra");
});
