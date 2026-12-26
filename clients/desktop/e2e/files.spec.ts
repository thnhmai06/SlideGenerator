import { existsSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { expect, test } from "./test";

test("the dialogs answer what the test queued, and nothing without it", async ({ app, files }) => {
  files.next(["/a.xlsx"]);
  const picked = await app.evaluate(async () => {
    const ask = { title: "t", kind: "k", extensions: ["xlsx"] };
    const { pick } = window.testPlatform.files;
    return [await pick(ask), await pick(ask)];
  });
  expect(picked).toEqual([["/a.xlsx"], []]);
});

test("shows and saves a preview of the daemon, and no other file", async ({ app, files, daemon }) => {
  // The daemon empties the folder of the previews when it starts: once it has answered, that is over.
  await app.getByRole("tab", { name: "Progress" }).click();
  await expect(app.getByText("No runs in progress")).toBeVisible();
  const previews = join(daemon.folder, "Previews", "a");
  mkdirSync(previews, { recursive: true });
  const preview = join(previews, "1.png");
  writeFileSync(preview, "png");
  const copy = join(files.documents, "copy.png");
  files.next(copy);

  const [shown, hidden, saved] = await app.evaluate(
    async ([preview, other]) => {
      const { previewUrl, savePreview } = window.testPlatform.files;
      const status = async (path: string) => (await fetch(previewUrl(path))).status;
      return [await status(preview), await status(other), await savePreview(preview, "copy.png")];
    },
    [preview, join(daemon.folder, "Settings", "UserSettings.json")],
  );

  expect([shown, hidden, saved]).toEqual([200, 403, true]);
  expect(readFileSync(copy, "utf8")).toBe("png");
  expect(existsSync(preview)).toBe(true);
});

test("reads a log to its last whole line and tells when a file changed", async ({ app, daemon }) => {
  const log = join(daemon.folder, "Logs", "Runs", "a.log");
  mkdirSync(join(daemon.folder, "Logs", "Runs"), { recursive: true });
  writeFileSync(log, "một\nhai\nb");

  const read = await app.evaluate(async (log) => {
    const { readLog, modified } = window.testPlatform.files;
    return { part: await readLog(log, 0), times: await modified([log, `${log}.none`]) };
  }, log);

  expect(read.part).toEqual({ text: "một\nhai\n", end: Buffer.byteLength("một\nhai\n") });
  expect(read.times).toEqual([expect.any(Number), null]);
});

test("tells of dropped files and records what is opened", async ({ app, files }) => {
  await app.evaluate(() => {
    window.testPlatform.files.onDrop({
      over: () => {},
      left: () => {},
      dropped: (paths) => void window.testPlatform.files.open(paths[0]),
    });
  });
  await files.over();
  await files.drop(["/a.pptx"]);
  await expect.poll(() => files.opened).toEqual([{ how: "open", path: "/a.pptx" }]);
});
