import { expect, test } from "./test";

test("opens on New once the daemon has answered", async ({ app }) => {
  await expect(app.getByRole("tab", { name: "New" })).toHaveAttribute("aria-selected", "true");
  await expect(app.getByRole("heading", { name: "New" })).toBeVisible();
  await expect(app.getByRole("img", { name: "SlideFiller" })).toHaveCount(0); // the splash is gone
});

test("a key skips the splash", async ({ app }) => {
  await app.getByRole("img", { name: "SlideFiller" }).waitFor();
  await app.keyboard.press("Enter");
  await expect(app.locator(".kit-splash")).toHaveClass(/is-out/, { timeout: 1000 });
});

test("shortcuts open the tabs and the settings", async ({ app }) => {
  await expect(app.getByRole("heading", { name: "New" })).toBeVisible();
  await app.keyboard.press("Control+2");
  await expect(app.getByRole("heading", { name: "Progress" })).toBeVisible();
  await app.keyboard.press("Control+3");
  await expect(app.getByRole("heading", { name: "Results" })).toBeVisible();
  await app.keyboard.press("Control+,");
  await expect(app.getByRole("dialog", { name: "Settings" })).toBeVisible();
  await app.keyboard.press("Control+1");
  await expect(app.getByRole("dialog")).toHaveCount(0);
  await expect(app.getByRole("heading", { name: "New" })).toBeVisible();
});

test("a dialog keeps the keyboard and gives it back", async ({ app }) => {
  const about = app.getByRole("button", { name: "About" });
  await about.click();
  const dialog = app.getByRole("dialog", { name: "About" });
  await expect(dialog).toBeFocused();
  for (let press = 0; press < 3; press++) {
    await app.keyboard.press("Tab");
    await expect(app.locator(".kit-topbar :focus, .kit-main :focus")).toHaveCount(0);
  }
  await app.keyboard.press("Escape");
  await expect(about).toBeFocused();
});

test("the guide opens in the language of the app", async ({ app }) => {
  const opened = () =>
    app.evaluate(() => window.shellCalls.filter(([call]) => call === "openPage").map(([, address]) => address));
  await app.getByRole("button", { name: "User guide" }).click();
  expect(await opened()).toEqual(["https://thnhmai06.github.io/SlideFiller/"]);

  await app.evaluate(() => localStorage.setItem("preferences", '{"language":"vi"}'));
  await app.reload();
  await app.getByRole("button", { name: "Hướng dẫn sử dụng" }).click();
  expect(await opened()).toEqual(["https://thnhmai06.github.io/SlideFiller/vi/"]);
});

test("the theme goes round and survives a restart", async ({ app }) => {
  await app.emulateMedia({ colorScheme: "light" });
  await app.getByRole("button", { name: /^Theme: System/ }).click();
  await app.getByRole("button", { name: /^Theme: Light/ }).click();
  await expect(app.locator(".dark .kit")).toBeVisible();

  await app.reload();
  await expect(app.getByRole("button", { name: /^Theme: Dark/ })).toBeVisible();
  await expect(app.locator(".dark .kit")).toBeVisible();
});

test("loses and finds the daemon without a word", async ({ app, daemon }) => {
  await expect(app.getByRole("heading", { name: "New" })).toBeVisible();
  await app.keyboard.press("Control+2");
  await daemon.kill();
  await expect(app.getByRole("heading", { name: "Progress" })).toBeVisible();

  const asked = app.waitForEvent("console", (message) => message.text() === "bridge: opened");
  daemon.start();
  await asked;
  await expect(app.getByRole("heading", { name: "Progress" })).toBeVisible();
  await expect(app.locator("[aria-busy=true]")).toHaveCount(0);
});

test.describe("in the web view of Linux", () => {
  test.use({
    userAgent: "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/26.0 Safari/605.1.15",
  });

  test("the theme fades without a view transition, which would end its process", async ({ app }) => {
    await app.emulateMedia({ colorScheme: "light" });
    await app.evaluate(() => {
      document.startViewTransition = () => {
        throw new Error("the web process is gone");
      };
    });
    await app.getByRole("button", { name: /^Theme: System/ }).click();
    await app.getByRole("button", { name: /^Theme: Light/ }).click();
    await expect(app.locator(".dark .kit")).toBeVisible();

    const root = app.locator(".kit-root");
    await expect(root).toHaveAttribute("data-fading");
    await expect(root).not.toHaveAttribute("data-fading");
    await expect(root).not.toHaveAttribute("style", /transition/);
  });
});
