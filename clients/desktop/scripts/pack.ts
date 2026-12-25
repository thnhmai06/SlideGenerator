/**
 * Makes the package of this system: the app with the daemon beside it, as Velopack updates them.
 *
 *   bun scripts/pack.ts [--output <folder>]
 *
 * `RELEASE_DATE` (yyyy-MM-dd) is the day of the release, today when it is not set.
 */
import { spawnSync } from "node:child_process";
import { copyFileSync, mkdirSync, mkdtempSync, readFileSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { parseArgs } from "node:util";
import { releaseNotes } from "./notes";

const desktop = resolve(import.meta.dirname, "..");
const root = resolve(desktop, "../..");
const { output } = parseArgs({ options: { output: { type: "string", default: join(desktop, "release") } } }).values;

const [system, icon] = {
  win32: ["win", "icon.ico"] as const,
  linux: ["linux", "icon.png"] as const,
  darwin: ["osx", "icon.icns"] as const,
}[process.platform as "win32" | "linux" | "darwin"];
const target = `${system}-${process.arch}`; // both the runtime of .NET and the channel of the updates
const exe = process.platform === "win32" ? ".exe" : "";
const date = process.env.RELEASE_DATE || new Date().toISOString().slice(0, 10);

const app = JSON.parse(readFileSync(join(desktop, "src-tauri/tauri.conf.json"), "utf8"));
const version: string = app.version;
const project = join(root, "daemon/src/SlideFiller/SlideFiller.csproj");
if (!readFileSync(project, "utf8").includes(`<Version>${version}</Version>`)) {
  throw new Error(`The daemon does not have the version of the app, ${version}.`);
}

function run(program: string, ...rest: string[]): void {
  console.log(`> ${[program, ...rest].join(" ")}`);
  const env = { ...process.env, RELEASE_DATE: date };
  const { status, error } = spawnSync(program, rest, { cwd: desktop, env, stdio: ["ignore", "inherit", "inherit"] });
  if (status !== 0) throw error ?? new Error(`${program} ended with ${status}.`);
}

const work = mkdtempSync(join(tmpdir(), "slidefiller-pack-"));
const content = join(work, "app");
mkdirSync(content);

run("bun", "run", "tauri", "build", "--no-bundle");
copyFileSync(join(desktop, "src-tauri/target/release", `SlideFiller${exe}`), join(content, `SlideFiller${exe}`));
// Both programs are called SlideFiller, so the daemon has a folder of its own.
run("dotnet", "publish", project, "-c", "Release", "-r", target, "--self-contained", "-o", join(content, "daemon"));
// Publishing cuts out the code that is not used. What was cut by mistake shows here, and not at a user's.
process.env.SLIDEFILLER_DAEMON = join(content, "daemon", `SlideFiller${exe}`);
run("bun", "run", "test:e2e", "package.spec.ts");

const folder = resolve(output);
mkdirSync(folder, { recursive: true });
const notes = join(folder, "notes.md");
writeFileSync(notes, releaseNotes(readFileSync(join(root, "CHANGELOG.md"), "utf8"), version, date));

run("dotnet", "tool", "restore");
run(
  "dotnet",
  ...["vpk", "--yes", "pack", "--packId", "SlideFiller", "--packTitle", "SlideFiller"],
  ...["--packVersion", version, "--packAuthors", "thnhmai06", "--packDir", content, "--mainExe", `SlideFiller${exe}`],
  ...["--channel", target, "--runtime", target, "--releaseNotes", notes, "--delta", "None"],
  ...["--icon", join(desktop, "src-tauri/icons", icon), "--outputDir", folder],
  // The app is one portable package: there is no installer.
  ...(system === "linux" ? ["--categories", "Office"] : ["--noInst"]),
  ...(system === "osx" ? ["--bundleId", app.identifier] : []),
);
