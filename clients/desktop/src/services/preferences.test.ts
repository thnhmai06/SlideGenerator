import { expect, test, vi } from "vitest";
import { createPreferences } from "./preferences";

const file = (content: unknown) => ({ load: async () => content, save: vi.fn(async () => {}) });

test("load_noFile_isInEnglish", async () => {
  expect((await createPreferences(file(null))).getState()).toEqual({
    language: "en",
    theme: "system",
    closeToTray: true,
  });
});

test("load_brokenFields_keepsTheGoodOnes", async () => {
  const stored = { language: "xx", theme: "dark", closeToTray: "yes", old: 1 };

  const preferences = await createPreferences(file(stored));

  expect(preferences.getState()).toEqual({ language: "en", theme: "dark", closeToTray: true });
});

test("change_savesTheWholeFile", async () => {
  const target = file(null);
  const preferences = await createPreferences(target);

  preferences.setState({ closeToTray: false });

  expect(target.save).toHaveBeenCalledExactlyOnceWith({ language: "en", theme: "system", closeToTray: false });
});
