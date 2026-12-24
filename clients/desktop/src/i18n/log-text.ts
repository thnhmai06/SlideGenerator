import type { Content, Problem } from "@/daemon/contract";
import type { Words } from "./en";
import { problemText } from "./problem-text";

type Line = { level: string; content: Content | Problem | null; message?: string };

/** What a line of the log of a run says. `workbook` is the file name of the workbook the line belongs to. */
export function logText(words: Words, line: Line, workbook = ""): string {
  const { content } = line;
  if (!content) return line.message ?? "";
  const text = (words.log.lines as Record<string, unknown>)[content.type] as
    | ((content: Content, at: { workbook: string; causes: string }) => string)
    | undefined;
  if (text) {
    const causes =
      content.type === "Picture.Missing" ? content.causes.map((c) => problemText(words, c)).join("; ") : "";
    return text(content as Content, { workbook, causes });
  }
  // A type of a newer daemon has only its English sentence: a problem carries it, any other content leaves it on the line.
  const problem = problemText(words, content as Problem) as string | undefined;
  if (!problem) return line.message ?? content.type;
  return line.level === "Error" || line.level === "Critical" ? words.log.error(problem) : problem;
}
