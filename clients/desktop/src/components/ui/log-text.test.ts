import { describe, expect, test } from "vitest";
import { logText } from "@/components/ui/log-text";

describe("logText", () => {
  test("logText_lines_writeLevelMessageAndError", () => {
    const at = "2026-12-24T08:30:00Z";
    const text = logText([
      { timestamp: at, level: "Information", message: "Bắt đầu" },
      { timestamp: at, level: "Error", message: "Không mở được file", error: "Template.Locked" },
    ]);

    const [first, second, detail] = text.split("\n");
    expect(first).toMatch(/2026.* INFORMATION Bắt đầu$/);
    expect(second).toMatch(/ ERROR Không mở được file$/);
    expect(detail).toBe("  ! Template.Locked");
  });
});
