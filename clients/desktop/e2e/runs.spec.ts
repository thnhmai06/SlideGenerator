import { once } from "node:events";
import { mkdirSync, writeFileSync } from "node:fs";
import { createServer, type ServerResponse } from "node:http";
import type { AddressInfo } from "node:net";
import { join, resolve } from "node:path";
import type { TestDaemon } from "./daemon";
import { expect, test } from "./test";

const TEMPLATE = resolve(import.meta.dirname, "../../../daemon/tests/fixtures/data/Template.pptx");

/** Asks the daemon as another client would, so the app only hears of it. */
async function ask(daemon: TestDaemon, message: string, body: unknown): Promise<{ result?: unknown }> {
  const socket = daemon.connect();
  await once(socket, "connect");
  const call = Buffer.from(JSON.stringify({ jsonrpc: "2.0", id: 1, method: "send", params: [message, body] }));
  const head = Buffer.alloc(4);
  head.writeUInt32BE(call.length);
  socket.write(Buffer.concat([head, call]));
  let buffer = Buffer.alloc(0);
  return new Promise((done) =>
    socket.on("data", (chunk: Buffer) => {
      buffer = Buffer.concat([buffer, chunk]);
      while (buffer.length >= 4 && buffer.length >= 4 + buffer.readUInt32BE()) {
        const end = 4 + buffer.readUInt32BE();
        const answer = JSON.parse(buffer.toString("utf8", 4, end));
        buffer = buffer.subarray(end);
        if (answer.id !== 1) continue;
        socket.destroy();
        done(answer);
      }
    }),
  );
}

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

test("a run is listed while it works, ends in Results and can be deleted there", async ({ app, daemon }) => {
  // Only a daemon that answered says that there is nothing: it listens now.
  await app.getByRole("tab", { name: "Progress" }).click();
  await expect(app.getByText("No runs under way")).toBeVisible();
  const picture = await slowPicture();
  const workbook = join(daemon.folder, "Grades.csv");
  writeFileSync(workbook, `Provider,Photo\nAlpha,${picture.url}\n`);
  mkdirSync(join(daemon.folder, "out"));
  const answer = await ask(daemon, "generation.run", {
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

  const run = app.getByRole("button", { name: "Term 2", exact: true });
  await expect(run).toBeVisible();
  await expect(app.getByText("01 running · 01 run")).toBeVisible();

  picture.release();
  await expect(app.getByText("No runs under way")).toBeVisible();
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
