import { expect, test, vi } from "vitest";
import type { Run, Status } from "@/daemon/contract";
import { fakePlatform } from "@/platform/fake-platform";
import { createServices } from "./services";

const run = (name: string, status: Status) => ({ name, status, workbooks: [] }) as unknown as Run;

async function setUp(...runs: Run[]) {
  const done: string[] = [];
  const platform = fakePlatform({
    shell: {
      show: () => void done.push("show"),
      hide: () => void done.push("hide"),
      quit: async (restart) => void done.push(restart ? "restart" : "quit"),
    },
  });
  platform.pipe.release = async () => void done.push("release");
  platform.pipe.reply = (message) => {
    if (message === "run.list") return { revision: 0, runs };
    if (message !== "daemon.shutdown") return undefined;
    done.push(message);
    return {};
  };
  const services = await createServices(platform);
  platform.pipe.connect();
  await vi.waitFor(() => expect(services.mirror.getState().runs).not.toBeNull());
  return { leaving: services.leaving, platform, done };
}

test("ask_nothingAtWork_stopsTheDaemonAndQuits", async () => {
  const { leaving, done } = await setUp(run("A", "Paused"), run("B", "Failed"));
  leaving.ask();
  await vi.waitFor(() => expect(done).toEqual(["hide", "release", "daemon.shutdown", "quit"]));
});

test("ask_runsAtWork_asksFirst_andStaysWhenRefused", async () => {
  const { leaving, done } = await setUp(run("A", "Running"), run("B", "Pending"), run("C", "Complete"));
  leaving.ask();
  expect(leaving.store.getState()).toEqual({ restart: false, runs: 2, going: false });
  leaving.cancel();
  expect(leaving.store.getState()).toBeNull();
  expect(done).toEqual(["show"]);
});

test("confirm_twice_leavesOnce_andKeepsTheWindowForARestart", async () => {
  const { leaving, done } = await setUp(run("A", "Running"));
  leaving.ask(true);
  leaving.confirm();
  leaving.confirm();
  leaving.cancel();
  leaving.ask();
  await vi.waitFor(() => expect(done).toEqual(["show", "release", "daemon.shutdown", "restart"]));
});

test("ask_withoutAConnection_quits", async () => {
  const { leaving, platform, done } = await setUp();
  platform.pipe.disconnect();
  leaving.ask();
  await vi.waitFor(() => expect(done).toEqual(["hide", "release", "quit"]));
});

test("ask_aDaemonThatDoesNotAnswer_isNotWaitedForLong", async () => {
  const { leaving, platform, done } = await setUp();
  platform.pipe.reply = () => undefined;
  vi.useFakeTimers();
  leaving.ask();
  await vi.advanceTimersByTimeAsync(4000);
  expect(done).toEqual(["hide", "release"]);
  await vi.advanceTimersByTimeAsync(1000);
  vi.useRealTimers();
  expect(done).toEqual(["hide", "release", "quit"]);
});
