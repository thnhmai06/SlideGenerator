import type { Problem } from "@/daemon/contract";
import type { Words } from "./en";

/** What a problem is, in one short sentence. A type of a newer daemon has only its English message. */
export function problemText(words: Words, problem: Problem): string {
  const text = words.problems.short[problem.type] as ((problem: Problem) => string) | undefined;
  return text ? text(problem) : problem.message;
}

/** What to do about the problem that stopped a worksheet, or `null`. */
export function problemHelp(words: Words, problem: Problem, now: { kept: boolean; inApp: boolean }): string | null {
  const text = words.problems.help[problem.type] as ((problem: Problem, at: typeof now) => string) | undefined;
  return text ? text(problem, now) : null;
}
