import { resolve } from "node:path";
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
