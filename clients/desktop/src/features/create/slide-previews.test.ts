import { afterEach, beforeEach, describe, expect, test, vi } from "vitest";
import { DaemonClient } from "@/daemon/client";
import { FakePipe } from "@/daemon/fake-pipe";
import { createSlidePreviews, type Deck } from "./slide-previews";

const deck: Deck = { path: "/t.pptx", modified: 1 };
const answered = (slides: number[]) => slides.map((slide) => ({ slide, path: `/p/${slide}.png`, error: null }));

function setup() {
  const pipe = new FakePipe();
  const previews = createSlidePreviews(new DaemonClient(pipe));
  pipe.connect();
  const asked = () => pipe.sent.map((call) => (call.params[1] as { slides: number[] }).slides);
  const reply = async (index: number) => {
    pipe.answer(index, answered(asked()[index]));
    await vi.runAllTimersAsync();
  };
  return { pipe, previews, asked, reply };
}
const want = (previews: ReturnType<typeof createSlidePreviews>, slides: number[], of = deck) =>
  slides.map((slide) => previews.want(of, slide));

beforeEach(() => vi.useFakeTimers());
afterEach(() => vi.useRealTimers());

describe("slide previews", () => {
  test("asks for a few slides at a time, and shows each as soon as it is there", async () => {
    const { previews, asked, reply } = setup();
    want(previews, [1, 2, 3, 4, 5]);
    await vi.runAllTimersAsync();
    expect(asked()).toEqual([[1], [2]]);

    await reply(1);
    expect(asked()).toEqual([[1], [2], [3]]);
    expect(previews.get(deck, 2)).toBe("/p/2.png");
    expect(previews.get(deck, 1)).toBeUndefined();
  });

  test("the slide looked at comes before those that wait", async () => {
    const { previews, asked, reply } = setup();
    want(previews, [1, 2, 3, 4, 5]);
    await vi.runAllTimersAsync();
    previews.want(deck, 5, true);
    await reply(0);
    expect(asked()).toEqual([[1], [2], [5]]);
  });

  test("asks each slide once, and again for another version of the template", async () => {
    const { previews, asked, reply } = setup();
    want(previews, [1]);
    await vi.runAllTimersAsync();
    await reply(0);
    want(previews, [1]);
    await vi.runAllTimersAsync();
    expect(asked()).toHaveLength(1);

    want(previews, [1], { ...deck, modified: 2 });
    await vi.runAllTimersAsync();
    expect(asked()).toHaveLength(2);
    expect(previews.get({ ...deck, modified: 2 }, 1)).toBeUndefined();
  });

  test("leaves out a slide nobody waits for any longer", async () => {
    const { previews, asked, reply } = setup();
    const [, , , , leave] = want(previews, [1, 2, 3, 4, 5]);
    await vi.runAllTimersAsync();
    leave();
    await reply(0);
    await reply(1);
    await reply(2);
    await reply(3);
    expect(asked()).toEqual([[1], [2], [3], [4]]);
  });

  test("a slide that cannot be drawn is not asked again", async () => {
    const { pipe, previews, asked } = setup();
    want(previews, [1]);
    await vi.runAllTimersAsync();
    pipe.answer(0, [{ slide: 1, path: null, error: { type: "Daemon.Failed", message: "m" } }]);
    await vi.runAllTimersAsync();
    expect(previews.get(deck, 1)).toBeNull();
    expect(asked()).toHaveLength(1);
  });

  test("a lost connection is asked again at the next one", async () => {
    const { pipe, previews, asked, reply } = setup();
    want(previews, [1]);
    await vi.runAllTimersAsync();
    pipe.disconnect();
    await vi.runAllTimersAsync();
    expect(previews.get(deck, 1)).toBeUndefined();

    pipe.connect();
    await vi.runAllTimersAsync();
    expect(asked()).toEqual([[1], [1]]);
    await reply(1);
    expect(previews.get(deck, 1)).toBe("/p/1.png");
  });
});

test("a daemon that starts again has emptied its folder, so the pictures are asked for anew", async () => {
  const { pipe, previews, asked, reply } = setup();
  want(previews, [2]);
  await vi.runAllTimersAsync();
  await reply(0);
  pipe.disconnect();
  expect(previews.get(deck, 2)).toBe("/p/2.png");
  pipe.connect();
  await vi.runAllTimersAsync();
  expect(asked()).toEqual([[2], [2]]);
});
