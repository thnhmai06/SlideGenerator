/**
 * Runs `act` soon after it is asked for, but at most once in `delay` milliseconds: what comes alone is not held back, and
 * what comes in a burst is done together.
 */
export function pace(delay: number, act: () => void) {
  let due: ReturnType<typeof setTimeout> | undefined;
  let last = Number.NEGATIVE_INFINITY;
  return {
    ask(): void {
      due ??= setTimeout(
        () => {
          due = undefined;
          last = performance.now();
          act();
        },
        Math.max(0, last + delay - performance.now()),
      );
    },
    cancel(): void {
      clearTimeout(due);
      due = undefined;
    },
  };
}
