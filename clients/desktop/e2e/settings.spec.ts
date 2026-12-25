import { expect, test } from "./test";

test("saves what changed to the daemon and shows what it refuses", async ({ app }) => {
  await expect(app.getByRole("heading", { name: "New" })).toBeVisible();
  await app.keyboard.press("Control+,");
  const settings = app.getByRole("dialog", { name: "Settings" });
  const save = settings.getByRole("button", { name: "Save", exact: true });
  await settings.getByRole("button", { name: "Network" }).click();
  const timeout = settings.getByLabel("Download timeout (seconds)");
  await expect(timeout).toHaveValue("30");
  await expect(save).toBeDisabled();

  await timeout.fill("0");
  await save.click();
  await expect(settings.getByRole("alert").filter({ hasText: "Enter at least 1" })).toBeVisible();

  await timeout.fill("45");
  await save.click();
  await expect(save).toBeDisabled();
  await app.reload();
  await expect(app.getByRole("heading", { name: "New" })).toBeVisible();
  await app.keyboard.press("Control+,");
  await settings.getByRole("button", { name: "Network" }).click();
  await expect(timeout).toHaveValue("45");

  await settings.getByRole("button", { name: "Restore defaults" }).click();
  await app.getByRole("dialog", { name: "Restore the defaults?" }).getByRole("button", { name: "Restore" }).click();
  await expect(timeout).toHaveValue("30");
});

test("keeps unsaved changes until the user says otherwise", async ({ app }) => {
  await expect(app.getByRole("heading", { name: "New" })).toBeVisible();
  await app.keyboard.press("Control+,");
  const settings = app.getByRole("dialog", { name: "Settings" });
  await settings.getByRole("button", { name: "Performance" }).click();
  const atOnce = settings.getByLabel("Worksheets at once");
  await atOnce.fill("2");

  // A shortcut goes past the question, and the draft is still there.
  await app.keyboard.press("Control+1");
  await app.keyboard.press("Control+,");
  await settings.getByRole("button", { name: "Performance" }).click();
  await expect(atOnce).toHaveValue("2");

  await app.keyboard.press("Escape");
  const question = app.getByRole("dialog", { name: "Save your changes?" });
  await expect(question).toContainText("You have 1 unsaved change.");
  await app.keyboard.press("Escape");
  await expect(question).toHaveCount(0);
  await app.keyboard.press("Escape");
  await question.getByRole("button", { name: "Discard changes" }).click();
  await expect(app.getByRole("dialog")).toHaveCount(0);
});

test("shows the log of the daemon", async ({ app }) => {
  await expect(app.getByRole("heading", { name: "New" })).toBeVisible();
  await app.keyboard.press("Control+,");
  await app.getByRole("button", { name: "Diagnostics" }).click();
  await expect(app.getByRole("log")).toContainText("Ready on pipe");
});

test("About tells of the daemon and opens pages outside", async ({ app, daemon }) => {
  await app.getByRole("button", { name: "About" }).click();
  const about = app.getByRole("dialog", { name: "About" });
  await expect(about.getByRole("button", { name: daemon.folder, exact: true })).toBeVisible();
  await expect(about.getByText("Updates not checked")).toBeVisible();
  await about.getByRole("link", { name: "Report a bug" }).click();
  const calls = await app.evaluate(() => window.shellCalls);
  expect(calls.find(([call]) => call === "openPage")?.[1]).toContain("/issues/new?body=App+version");
});
