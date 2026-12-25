import { once } from "node:events";
import { readFileSync, statSync, writeFileSync } from "node:fs";
import { createServer } from "node:http";
import type { AddressInfo } from "node:net";
import { join, resolve } from "node:path";
import { expect, test } from "./test";

const DATA = resolve(import.meta.dirname, "../../../daemon/tests/fixtures/data");
const PHOTO = resolve(import.meta.dirname, "../../../assets/logo/app-icon.png");

/**
 * `scripts/pack.ts` runs this against the daemon it is about to pack. Code that is not used is cut out of that one, and
 * what was cut by mistake shows only when it is called: so this calls what the daemon does with every library it has.
 */
test("the daemon does all of its work", async ({ daemon }) => {
  test.setTimeout(120_000);
  const ask = async <T>(message: string, body: unknown = {}) => {
    const answer = await daemon.ask(message, body);
    expect(answer, message).toHaveProperty("result");
    return answer.result as T;
  };
  await expect(async () => void (await ask("daemon.getInfo"))).toPass({ timeout: 60_000 });

  await test.step("reads every kind of workbook", async () => {
    const people = { sheets: [{ name: "People", rows: 2, headers: ["Name", "Age"] }] };
    for (const name of ["People.xls", "People.xlsx", "People.xltx"]) {
      expect(await ask("document.workbook.summarize", { path: join(DATA, "formats", name) }), name).toEqual(people);
    }
    const locked = { path: join(DATA, "formats/People-protected.xlsx"), password: "secret" };
    expect(await ask("document.workbook.summarize", locked)).toEqual(people);
    await ask("document.workbook.summarize", { path: join(DATA, "formats/10x10.xlsb") });
    const encrypted = await daemon.ask("document.workbook.summarize", { path: join(DATA, "formats/Encrypted.xls") });
    expect(encrypted.error).toMatchObject({ data: { type: "Workbook.PasswordRequired" } });
  });

  await test.step("draws the slides of a template", async () => {
    const path = join(DATA, "Layouts.pptx");
    const { slides } = await ask<{ slides: { slide: number }[] }>("document.template.summarize", { path });
    const previews = await ask<{ path: string; error: unknown }[]>("document.template.previewSlides", {
      path,
      slides: slides.map(({ slide }) => slide),
    });
    for (const preview of previews) {
      expect(preview.error).toBeNull();
      expect(statSync(preview.path).size).toBeGreaterThan(1000);
    }
  });

  await test.step("keeps a setting", async () => {
    await ask("settings.update", { performance: { maxConcurrentWorksheets: 3 } });
    expect(await ask("settings.get")).toMatchObject({ settings: { performance: { maxConcurrentWorksheets: 3 } } });
  });

  await test.step("fills charts and notes, and crops pictures from the network", async () => {
    const server = createServer((_, response) => response.end(readFileSync(PHOTO)));
    server.listen(0, "127.0.0.1");
    await once(server, "listening");
    const photo = `http://127.0.0.1:${(server.address() as AddressInfo).port}/photo.png`;
    const workbook = join(daemon.folder, "People.csv");
    writeFileSync(workbook, `Name,Photo\nAn,${photo}?1\nBình,${photo}?2\n`);
    const middle = { x: 0.5, y: 0.5 };
    const anchor = (anchorType: string) => ({ type: "Anchor", anchorRatio: middle, pivot: middle, anchorType });
    const mapping = (template: string, slide: number, shape: string, placeholder: string, crops: unknown[]) => ({
      sources: [{ workbook: { path: workbook }, worksheet: "People" }],
      template: { path: join(DATA, template), slide },
      texts: [{ placeholders: [placeholder], columns: ["Name"] }],
      images: [{ shapes: [shape], columns: ["Photo"], crops }],
      fillNotes: true,
    });
    await ask("generation.run", {
      name: "Package",
      saveFolder: join(daemon.folder, "out"),
      presentationType: "Pptx",
      allowLocalPaths: false,
      recipe: {
        mappings: [
          mapping("Layouts.pptx", 1, "InnerPicture", "name", [anchor("Face"), anchor("Image")]),
          mapping("Template.pptx", 1, "Picture 7", "Provider", [{ type: "Interest", interestType: "All" }]),
        ],
      },
    });
    const run = async () => (await ask<{ runs: { status: string }[] }>("run.list")).runs[0];
    await expect.poll(async () => (await run())?.status, { timeout: 60_000 }).toMatch(/Complete|Failed/);
    expect(await run()).toMatchObject({ status: "Complete", warnings: 0 });
    server.close();
  });

  await daemon.ask("daemon.shutdown", {}).catch(() => {});
  expect(await daemon.exited()).toBe(0);
});
