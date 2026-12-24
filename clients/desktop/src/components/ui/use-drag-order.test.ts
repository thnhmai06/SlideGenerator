import { expect, test } from "vitest";
import { movedIndex, moveItem } from "./use-drag-order";

test("moving an item shifts the ones between", () => {
  expect(moveItem(["a", "b", "c", "d"], 0, 2)).toEqual(["b", "c", "a", "d"]);
  expect(moveItem(["a", "b", "c", "d"], 3, 1)).toEqual(["a", "d", "b", "c"]);
});

test("a place kept by index follows its item", () => {
  for (const [from, to] of [
    [0, 2],
    [3, 1],
    [1, 1],
  ]) {
    const list = ["a", "b", "c", "d"];
    const moved = moveItem(list, from, to);
    expect(list.map((_, index) => moved[movedIndex(index, from, to)])).toEqual(list);
  }
});
