import { expect, test } from "vitest";
import { releaseNotes } from "./notes";

const CHANGELOG = `# Changelog

## [Unreleased]

### Added

- Not out yet.

## [2.0.0] - 2027-01-05

### Added

- One run can use several
  workbooks.

## [1.0.0]

- Old.

[2.0.0]: https://example.org
`;

test("the notes are the section of the version, under its date", () => {
  expect(releaseNotes(CHANGELOG, "2.0.0", "2027-01-05")).toBe(
    "Date: 2027-01-05\n\n### Added\n\n- One run can use several\n  workbooks.\n",
  );
});

test("a version without a section takes what is not released yet", () => {
  expect(releaseNotes(CHANGELOG, "3.0.0", "2027-02-01")).toBe("Date: 2027-02-01\n\n### Added\n\n- Not out yet.\n");
});

test("the last section ends before the links", () => {
  expect(releaseNotes(CHANGELOG, "1.0.0", "2026-01-01")).toBe("Date: 2026-01-01\n\n- Old.\n");
});

test("a changelog without either is refused", () => {
  expect(() => releaseNotes("# Changelog\n", "2.0.0", "2027-01-05")).toThrow("CHANGELOG.md");
});
