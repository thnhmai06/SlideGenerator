import { startSlowRun } from "./slow-run";
import { expect, test } from "./test";

test("a run is listed while it works, ends in Results and can be deleted there", async ({ app, daemon }) => {
  // Only a daemon that answered says that there is nothing: it listens now.
  await app.getByRole("tab", { name: "Progress" }).click();
  await expect(app.getByText("No runs in progress")).toBeVisible();
  const picture = await startSlowRun(daemon);

  const run = app.getByRole("button", { name: "Term 2", exact: true });
  await expect(run).toBeVisible();
  await expect(app.getByText("01 running · 01 run")).toBeVisible();

  picture.release();
  await expect(app.getByText("No runs in progress")).toBeVisible();
  await app.getByRole("tab", { name: /Results/ }).click();
  await run.click();
  await app.getByRole("button", { name: "Go to 01 warning" }).first().click();
  // The workbook and its one worksheet have the same name.
  await expect(app.getByRole("button", { name: "Grades", exact: true }).last()).toHaveAttribute(
    "aria-expanded",
    "true",
  );

  await app.getByRole("button", { name: "Delete the run from Results" }).click();
  await app.getByRole("dialog").getByRole("button", { name: "Delete from Results" }).click();
  await expect(app.getByText("No results yet")).toBeVisible();
  picture.close();
});
