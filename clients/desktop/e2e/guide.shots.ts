import { copyFile, mkdir } from "node:fs/promises";
import { join, resolve } from "node:path";
import type { Page } from "@playwright/test";
import { en } from "@/i18n/en";
import { vi } from "@/i18n/vi";
import { drawOverview, type Overview } from "./overview";
import { expect, test } from "./test";

const SITE = resolve(import.meta.dirname, "../../../docs/site/static");
const README = resolve(import.meta.dirname, "../../../assets/readme");
/** The files the guide offers. `GUIDE_SAMPLES` is a copy of them with other picture links, for when the site is not there. */
const SAMPLES = process.env.GUIDE_SAMPLES ?? join(SITE, "samples");

const VIEWPORT = { width: 1200, height: 860 };

const GUIDES = [
  {
    language: "en",
    words: en,
    workbook: "Staff.xlsx",
    template: "TeamCard.pptx",
    texts: ["Name", "Role", "City", "Email"],
    picture: "Photo",
    sheet: "Design",
    overview: {
      labels: { workbook: "Workbook", template: "Template", slide: (n: number) => `Slide from row ${n}` },
      table: [
        ["Name", "Role", "City", "Photo"],
        ["Laura Bennett", "Product Designer", "Lisbon", "https://…"],
        ["Daniel Hughes", "Illustrator", "Dublin", "https://…"],
      ],
    },
  },
  {
    language: "vi",
    words: vi,
    workbook: "NhanSu.xlsx",
    template: "TheNhanSu.pptx",
    texts: ["Họ tên", "Chức vụ", "Thành phố", "Email"],
    picture: "Ảnh",
    sheet: "Thiết kế",
    overview: {
      labels: { workbook: "Workbook", template: "Mẫu", slide: (n: number) => `Slide từ hàng ${n}` },
      table: [
        ["Họ tên", "Chức vụ", "Thành phố", "Ảnh"],
        ["Nguyễn Thu Hà", "Thiết kế sản phẩm", "Hà Nội", "https://…"],
        ["Trần Minh Đức", "Họa sĩ minh họa", "Huế", "https://…"],
      ],
    },
  },
];

/** The README shows people of a run whose workbook is not in the repository. */
const README_OVERVIEW: Overview = {
  labels: GUIDES[0].overview.labels,
  table: [
    ["Name", "Role", "City", "Photo"],
    ["Laura Bennett", "Product Designer", "Lisbon", "https://…"],
    ["Daniel Hughes", "Software Engineer", "Toronto", "https://…"],
  ],
  template: join(README, "template-1.png"),
  slides: [join(README, "result-1.png"), join(README, "result-2.png")],
};

const shots = test.extend<{ language: string }>({
  language: ["en", { option: true }],
  page: async ({ page, language }, use) => {
    await page.addInitScript(
      (language) => localStorage.setItem("preferences", JSON.stringify({ language, theme: "light" })),
      language,
    );
    await use(page);
  },
});

for (const { language, words, workbook, template, texts, picture, sheet, overview } of GUIDES) {
  shots.describe(language, () => {
    shots.use({ language, viewport: VIEWPORT });

    shots("takes the pictures of the guide", async ({ app, daemon, files }) => {
      shots.setTimeout(120_000);
      const folder = join(SITE, "img", language);
      await mkdir(folder, { recursive: true });
      const shot = async (name: string, what: { screenshot: Page["screenshot"] } = app) => {
        await app.mouse.move(0, 0);
        await app.waitForTimeout(700); // the folds and fades end
        // The folder of the test says nothing to a reader.
        await app.evaluate(
          ([from, to]) => {
            for (const input of document.querySelectorAll("input")) input.value = input.value.replace(from, to);
          },
          [files.documents, "/home/laura/Documents"],
        );
        await what.screenshot({ path: join(folder, `${name}.png`) });
      };
      const button = (name: string | RegExp) => app.getByRole("button", { name }).first();
      const { create, rules, shell } = words;
      /** Opens a step, takes its picture and closes it. */
      const step = async (number: number, name: string, prepare: () => Promise<unknown>) => {
        const head = button(new RegExp(`^${number} ${name}`));
        if ((await head.getAttribute("aria-expanded")) !== "true") await head.click();
        await prepare();
        const open = await head.evaluateHandle((head) => {
          let frame = head as HTMLElement;
          while (frame.parentElement && frame.offsetHeight < (head as HTMLElement).offsetHeight + 40)
            frame = frame.parentElement;
          return frame;
        });
        await shot(`step-${number}`, open.asElement() ?? app);
        await head.click();
      };

      await expect(app.getByRole("heading", { name: create.title })).toBeVisible();
      await expect(app.locator(".kit-splash")).toHaveCount(0);
      await shot("new-empty");

      for (const name of [workbook, template]) await copyFile(join(SAMPLES, name), join(files.documents, name));
      const slides = join(files.documents, "Slides");
      files.next([join(files.documents, workbook)]);
      await button(create.add).click();
      await app.getByRole("textbox", { name: create.folder, exact: true }).fill(slides);
      await app.setViewportSize({ width: 1200, height: 1900 });
      const footer = app.locator(".sg-footbar");
      await shot("run-problem", footer);

      await step(1, create.steps.data, () => button(create.data.preview).click());
      await step(2, create.steps.template, async () => {
        files.next([join(files.documents, template)]);
        await button(rules.template.choose).click();
        await expect(app.locator("img[src*=__preview]").first()).toBeVisible({ timeout: 20_000 });
        await button(rules.template.preview).click();
        await shot("preview", app.getByRole("dialog"));
        await app.keyboard.press("Escape");
      });
      await step(3, create.steps.texts, async () => {
        for (const name of texts) {
          const columns = app.getByRole("combobox", { name: rules.text.columnsFor(name) });
          await columns.fill(name);
          await columns.press("Enter");
          await columns.blur();
        }
      });
      await step(4, create.steps.pictures, async () => {
        await button(rules.shapes.pick(picture)).click();
        const columns = app.getByRole("combobox", { name: rules.picture.columnsFor(picture) });
        await columns.fill(picture);
        await columns.press("Enter");
        await columns.blur();
        const crop = app.locator("[data-crop]").first();
        await crop.locator("[aria-expanded]").first().click();
        await shot("crop", crop);
        await crop.locator("[aria-expanded]").first().click();
      });
      await step(5, create.steps.output, async () => {});
      await app.setViewportSize(VIEWPORT);
      await shot("new-ready");
      await shot("run-info", app.locator(".kit-inputs"));
      await shot("run-ready", footer);

      // One worksheet after the other, and slow enough to be seen at work.
      await daemon.ask("settings.update", {
        network: { maxBytesPerSecond: 12_000 },
        performance: { maxConcurrentWorksheets: 1 },
      });
      await app.getByRole("button", { name: create.footer.run, exact: true }).click();
      // The run, its workbook and its worksheet, each inside the one before.
      const name = workbook.replace(".xlsx", "");
      const row = (name: string) => app.getByRole("button", { name, exact: true });
      const open = async () => {
        for (const item of [row(name).first(), row(name).last(), row(sheet)])
          if ((await item.getAttribute("aria-expanded")) !== "true") await item.click();
      };
      await open();
      await expect(app.getByText("04/04")).toBeVisible({ timeout: 40_000 });
      // The second worksheet is nearly at a standstill, so it is still at work in the pictures.
      await daemon.ask("settings.update", { network: { maxBytesPerSecond: 100 } });
      await app.setViewportSize({ width: 1200, height: 1100 });
      await shot("progress");
      await app.setViewportSize(VIEWPORT);
      const { frame } = words.runs;
      await app.getByRole("button", { name: frame.choose, exact: true }).click();
      await app.getByRole("checkbox", { name: frame.chooseAll }).check();
      await shot("progress-choose", app.locator(".kit-run__pin"));
      await app.keyboard.press("Escape");
      await daemon.ask("settings.update", { network: { maxBytesPerSecond: 0 } });
      await expect(app.getByText("07/07").first()).toBeVisible({ timeout: 30_000 });
      await app.getByRole("tab", { name: new RegExp(shell.results) }).click();
      await open();
      await shot("results");
      await app.setViewportSize({ width: 1200, height: 1400 });
      await row(words.log.rows.name("1")).click();
      await shot("rows", app.locator(".kit-run__rows").last());
      await app.setViewportSize(VIEWPORT);

      await button(new RegExp(`^${shell.settings}`)).click();
      await shot("settings");
      await app.keyboard.press("Escape");
      await button(new RegExp(`^${shell.about}`)).click();
      await shot("about");

      const draw = async (path: string, slides: number[]) => {
        const { result } = await daemon.ask("document.template.previewSlides", { path, slides });
        return (result as { path: string }[]).map((slide) => slide.path);
      };
      const [drawn] = await draw(join(files.documents, template), [1]);
      await copyFile(drawn, join(folder, "template.png"));
      const made = await draw(join(slides, name, `${sheet}.pptx`), [1, 2]);
      await app.keyboard.press("Escape");
      await drawOverview(app, { ...overview, template: drawn, slides: made }, join(folder, "overview.png"));
      if (language === "en") await drawOverview(app, README_OVERVIEW, join(README, "overview.png"));
    });
  });
}
