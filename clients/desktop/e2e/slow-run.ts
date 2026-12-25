import { once } from "node:events";
import { mkdirSync, writeFileSync } from "node:fs";
import { createServer, type ServerResponse } from "node:http";
import type { AddressInfo } from "node:net";
import { join, resolve } from "node:path";
import type { TestDaemon } from "./daemon";
import { expect } from "./test";

const TEMPLATE = resolve(import.meta.dirname, "../../../daemon/tests/fixtures/data/Template.pptx");

/** A picture that is not there, and is only said to be so when the test is ready: until then the run is at work. */
async function slowPicture() {
  const waiting: ServerResponse[] = [];
  let open = false;
  const missing = (response: ServerResponse) => response.writeHead(404).end();
  const server = createServer((_, response) => (open ? missing(response) : waiting.push(response)));
  server.listen(0, "127.0.0.1");
  await once(server, "listening");
  return {
    url: `http://127.0.0.1:${(server.address() as AddressInfo).port}/photo.png`,
    release() {
      open = true;
      for (const response of waiting.splice(0)) missing(response);
    },
    close: () => server.close(),
  };
}

/** Starts the run "Term 2" of one slide, which stays at work until the picture is released. */
export async function startSlowRun(daemon: TestDaemon) {
  const picture = await slowPicture();
  const workbook = join(daemon.folder, "Grades.csv");
  writeFileSync(workbook, `Provider,Photo\nAlpha,${picture.url}\n`);
  mkdirSync(join(daemon.folder, "out"));
  const answer = await daemon.ask("generation.run", {
    name: "Term 2",
    saveFolder: join(daemon.folder, "out"),
    presentationType: "Pptx",
    allowLocalPaths: false,
    recipe: {
      mappings: [
        {
          sources: [{ workbook: { path: workbook }, worksheet: "Grades" }],
          template: { path: TEMPLATE, slide: 1 },
          texts: [{ placeholders: ["Provider"], columns: ["Provider"] }],
          images: [{ shapes: ["Picture 7"], columns: ["Photo"], crops: [{ type: "Interest", interestType: "All" }] }],
          fillNotes: false,
        },
      ],
    },
  });
  expect(answer).toHaveProperty("result");
  return picture;
}
