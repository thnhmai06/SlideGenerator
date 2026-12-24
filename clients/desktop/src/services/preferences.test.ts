import { expect, test, vi } from "vitest";
import { createPreferences } from "./preferences";

const file = (content: unknown) => ({ load: async () => content, save: vi.fn(async () => {}) });

test("load_noFile_takesTheLanguageOfTheSystem", async () => {
  expect((await createPreferences(file(null), "vi-VN")).getState()).toEqual({
    language: "vi",
    theme: "system",
    closeToTray: true,
  });
  expect((await createPreferences(file(null), "fr-FR")).getState().language).toBe("en");
});

test("load_brokenFields_keepsTheGoodOnes", async () => {
  const stored = { language: "xx", theme: "dark", closeToTray: "yes", old: 1 };

  const preferences = await createPreferences(file(stored), "vi-VN");

  expect(preferences.getState()).toEqual({ language: "vi", theme: "dark", closeToTray: true });
});

test("change_savesTheWholeFile", async () => {
  const target = file(null);
  const preferences = await createPreferences(target, "vi-VN");

  preferences.setState({ closeToTray: false });

  expect(target.save).toHaveBeenCalledExactlyOnceWith({ language: "vi", theme: "system", closeToTray: false });
});
