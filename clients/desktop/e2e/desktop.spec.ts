import type { Page } from "@playwright/test";
import { startSlowRun } from "./slow-run";
import { expect, test } from "./test";

const calls = (app: Page, name: string) =>
  app.evaluate((name) => window.shellCalls.filter(([call]) => call === name).map(([, ...args]) => args[0]), name);

test("the window hides, says so once, and leaving pauses the runs and ends the daemon", async ({ app, daemon }) => {
  await app.getByRole("tab", { name: "Progress" }).click();
  await expect(app.getByText("No runs under way")).toBeVisible();
  const picture = await startSlowRun(daemon);
  await expect.poll(async () => (await calls(app, "setTitle")).at(-1)).toBe("0/1 (0%) - SlideFiller");
  await expect.poll(async () => (await calls(app, "setProgress")).at(-1)).toEqual({ part: 0 });

  await app.evaluate(() => window.shellListener?.closing());
  expect(await calls(app, "hide")).toHaveLength(1);

  await app.evaluate(() => window.shellListener?.chosen("quit"));
  const question = app.getByRole("dialog", { name: "Pause 1 run and quit?" });
  await expect(question).toBeVisible();
  await question.getByRole("button", { name: "Cancel" }).click();
  await expect(question).toHaveCount(0);

  await app.evaluate(() => window.shellListener?.chosen("quit"));
  await question.getByRole("button", { name: "Pause and quit" }).click();
  expect(await daemon.exited()).toBe(0);
  await expect.poll(() => calls(app, "quit")).toEqual([false]);
  picture.close();

  // The next start finds the run where it was left.
  daemon.start();
  await app.reload();
  await expect(app.getByRole("button", { name: "Term 2", exact: true })).toBeVisible();
  await expect(app.locator('[data-run="Term 2"]').getByText("Paused")).toBeVisible();
});

test("the tray leads to the tabs and the dialogs", async ({ app }) => {
  await expect(app.getByRole("heading", { name: "New" })).toBeVisible();
  await app.evaluate(() => window.shellListener?.chosen("results"));
  await expect(app.getByRole("heading", { name: "Results" })).toBeVisible();
  await app.evaluate(() => window.shellListener?.chosen("settings"));
  await expect(app.getByRole("dialog", { name: "Settings" })).toBeVisible();
});
