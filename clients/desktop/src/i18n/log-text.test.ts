import { expect, test } from "vitest";
import type { Content, Problem } from "@/daemon/contract";
import { en } from "./en";
import { logText } from "./log-text";
import { vi } from "./vi";

const line = (content: object | null, level = "Information") =>
  ({ level, content: content as Content | Problem | null, message: "raw" }) as const;

test("logText_aCause_isToldInsideTheLine", () => {
  const causes = [
    { type: "Picture.LinkUnreachable", message: "m", column: "Photo", source: "http://a.b/c", status: 404 },
  ];
  const missing = line({ type: "Picture.Missing", shape: "Portrait", usedFallback: false, causes }, "Warning");
  expect(logText(en, missing)).toBe(
    "No picture for “Portrait”, kept the one of the template: http://a.b/c: cannot be downloaded (404)",
  );
  expect(logText(vi, missing)).toContain("không tải được (404)");
});

test("logText_noCause_saysTheColumnsAreBlank", () => {
  const missing = line({ type: "Picture.Missing", shape: "Portrait", usedFallback: true, causes: [] }, "Warning");
  expect(logText(en, missing)).toBe("No picture for “Portrait”, used the replacement picture: the columns are blank");
  expect(logText(vi, missing)).toContain("các cột đều trống");
});

test("logText_texts_nameEachColumnAndWhatWasSkipped", () => {
  const skipped = [
    { column: "Name", error: null },
    { column: "Alias", error: "#N/A" },
  ];
  const texts = [
    { placeholder: "Who", column: "Old name", skipped },
    { placeholder: "Class", column: "Class", skipped: [] },
  ];
  expect(logText(vi, line({ type: "Row.TextsFilled", texts }))).toBe(
    "Đã điền 2 placeholder: Who ← Old name (Name trống, Alias bị lỗi #N/A), Class ← Class",
  );
  expect(logText(en, line({ type: "Row.TextsMissing", texts: [{ placeholder: "Who", skipped }] }, "Warning"))).toBe(
    "No text for 1 placeholder, left empty: Who (Name is blank, Alias has the error #N/A)",
  );
});

test("logText_ofAnOlderVersion_keepsItsSentence", () => {
  expect(logText(en, line({ type: "Row.TextsFilled", count: 4 }))).toBe("raw");
});

test("logText_aSkippedCrop_isToldWithThePicture", () => {
  const placed = { type: "Picture.Placed", shape: "Portrait", column: "Photo", crop: null };
  expect(logText(en, line({ ...placed, skipped: [] }))).toBe("Placed a picture in “Portrait” from column “Photo”");
  expect(logText(en, line({ ...placed, skipped: [{ type: "Anchor" }] }))).toContain("found no face");
});

test("logText_aProblem_isAnError_unlessItIsAWarning", () => {
  const locked = { type: "Workbook.Locked", message: "m", path: "/d/A.xlsx" };
  expect(logText(en, line(locked, "Error"))).toBe("Error: A.xlsx is open in another program");
  const column = { type: "Worksheet.ColumnNotFound", message: "m", path: "/d", worksheet: "A", column: "Photo" };
  expect(logText(en, line(column, "Warning"))).toBe("The worksheet has no column “Photo”");
});

test("logText_whatThisVersionDoesNotKnow_keepsItsSentence", () => {
  expect(logText(en, line(null))).toBe("raw");
  expect(logText(en, line({ type: "Picture.New", message: "said by a newer one" }, "Warning"))).toBe(
    "said by a newer one",
  );
  expect(logText(en, line({ type: "Row.New" }))).toBe("raw");
});
