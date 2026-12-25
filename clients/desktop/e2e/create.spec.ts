import { existsSync } from "node:fs";
import { join, resolve } from "node:path";
import { expect, test } from "./test";

const fixtures = resolve("../../daemon/tests/fixtures/data");

test("adds workbooks, reads their worksheets and says what a path lacks", async ({ app, files }) => {
  await expect(app.getByRole("heading", { name: "New" })).toBeVisible();
  files.next([`${fixtures}/Data.xlsx`, `${fixtures}/formats/People-protected.xlsx`]);
  await app.getByRole("button", { name: "Add workbook" }).click();
  await expect(app.getByText("Workbooks (02):")).toBeVisible();

  // The last one is open, and it has a password.
  await app.getByLabel("Workbook password").fill("secret");
  await app.getByRole("button", { name: "Unlock" }).click();
  await app.getByRole("button", { name: /Data.*worksheet/ }).click();
  await expect(app.getByRole("checkbox", { name: /^Use worksheet/ }).first()).toBeChecked();
  await app.getByRole("button", { name: "Preview" }).first().click();
  await expect(
    app
      .getByRole("region", { name: /^Preview of/ })
      .getByRole("row")
      .nth(1),
  ).toBeVisible();

  const path = app.getByRole("textbox", { name: "Workbook file path" });
  await path.fill("People.xlsx");
  await path.press("Enter");
  await expect(app.getByText("A full path is needed")).toBeVisible();

  await path.fill(`${fixtures}/Nothing.xlsx`);
  await path.press("Enter");
  await expect(app.getByText("The file does not exist or cannot be reached.")).toBeVisible();
});

test("runs what was prepared, and the presentation is there", async ({ app, files }) => {
  files.next([`${fixtures}/Data.xlsx`]);
  await app.getByRole("button", { name: "Add workbook" }).click();
  files.next([`${fixtures}/Template.pptx`]);
  await app.getByRole("button", { name: "Choose template" }).click();
  await expect(app.getByRole("button", { name: /^Slide 2/ })).toBeVisible();

  await app.getByRole("button", { name: /Replace text/ }).click();
  const columns = app.getByRole("combobox", { name: "Columns filling Provider" });
  await columns.fill("Provider");
  await columns.press("Enter");

  const run = app.getByRole("button", { name: "Run", exact: true });
  await expect(run).toBeDisabled(); // there is no save folder yet
  await app.getByRole("textbox", { name: "Save folder" }).fill(files.documents);
  await expect(run).toBeEnabled();
  await run.click();
  await expect(app.getByRole("heading", { name: "Progress" })).toBeVisible();
  const made = join(files.documents, "Data/Data.pptx");
  await expect.poll(() => existsSync(made), { timeout: 20_000 }).toBe(true);
});
