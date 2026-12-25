import { expect, test, vi } from "vitest";
import { ConnectionLost, DaemonClient, ProblemError } from "./client";
import { FakePipe } from "./fake-pipe";

function connected() {
  const pipe = new FakePipe();
  const client = new DaemonClient(pipe);
  pipe.connect();
  return { pipe, client };
}

test("send_writesThePositionalCall_andResolvesWithItsAnswer", async () => {
  const { pipe, client } = connected();

  const answer = client.send("run.pause", { runs: ["A"] });
  expect(pipe.sent[0]).toMatchObject({ jsonrpc: "2.0", method: "send", params: ["run.pause", { runs: ["A"] }] });
  pipe.answer(0, [{ run: "A", outcome: "Accepted" }]);

  await expect(answer).resolves.toEqual([{ run: "A", outcome: "Accepted" }]);
});

test("send_answersInAnotherOrder_reachTheirOwnRequests", async () => {
  const { pipe, client } = connected();

  const first = client.send("daemon.getInfo", {});
  const second = client.send("run.reorder", { runs: ["A"], before: null });
  pipe.answer(1, "NotFound");
  pipe.answer(0, { version: "2.0.0" });

  await expect(first).resolves.toEqual({ version: "2.0.0" });
  await expect(second).resolves.toBe("NotFound");
});

test("send_refusedRequest_rejectsWithTheProblem", async () => {
  const { pipe, client } = connected();
  const problem = { type: "Workbook.Locked", message: "m", path: "/in/a.xlsx" };

  const answer = client.send("document.workbook.summarize", { path: "/in/a.xlsx" });
  pipe.refuse(0, problem);

  const error = await answer.catch((e: unknown) => e);
  expect(error).toBeInstanceOf(ProblemError);
  expect((error as ProblemError).problem).toEqual(problem);
});

test("send_connectionLostBeforeTheAnswer_rejectsAndIsNotSentAgain", async () => {
  const { pipe, client } = connected();

  const answer = client.send("run.stop", { runs: ["A"] });
  pipe.disconnect();
  await expect(answer).rejects.toBeInstanceOf(ConnectionLost);
  pipe.connect();

  expect(pipe.sent).toHaveLength(1);
});

test("send_withoutAConnection_rejectsAtOnce", async () => {
  const client = new DaemonClient(new FakePipe());

  await expect(client.send("run.list", {})).rejects.toBeInstanceOf(ConnectionLost);
});

test("on_event_reachesItsListenersUntilTheyLeave", () => {
  const { pipe, client } = connected();
  const listener = vi.fn();
  const leave = client.on("run.deleted", listener);
  const body = { revision: 3, run: "A", timestamp: "t" };

  pipe.event("run.deleted", body);
  leave();
  pipe.event("run.deleted", body);

  expect(listener).toHaveBeenCalledExactlyOnceWith(body);
});

test("on_eventOfANewerDaemon_isIgnored", () => {
  const { pipe } = connected();

  expect(() => pipe.event("run.invented", {})).not.toThrow();
});
