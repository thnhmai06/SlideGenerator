import { describe, expect, test } from "vitest";
import { fuzzySearch } from "@/components/ui/fuzzy-search";

const columns = ["Họ và tên", "Ảnh", "Ảnh cũ", "HoSo", "Địa chỉ"];

describe("fuzzySearch", () => {
  test("fuzzySearch_nothingTyped_keepsEveryItem", () => {
    expect(fuzzySearch(columns, "  ")).toEqual(columns);
  });

  test("fuzzySearch_skippedLetters_findsName", () => {
    expect(fuzzySearch(columns, "hs")).toContain("HoSo");
  });

  test("fuzzySearch_noAccentsNoSpaces_findsVietnameseName", () => {
    expect(fuzzySearch(columns, "diachi")).toEqual(["Địa chỉ"]);
  });

  test("fuzzySearch_exactName_leads", () => {
    expect(fuzzySearch(["Ảnh cũ", "Ảnh"], "ảnh")[0]).toBe("Ảnh");
  });

  test("fuzzySearch_objects_searchesByNameOf", () => {
    const books = [{ name: "DiemHK1.xlsx" }, { name: "DanhSach.xlsx" }];
    expect(fuzzySearch(books, "diem", (book) => book.name)).toEqual([books[0]]);
  });

  test("fuzzySearch_noMatch_returnsNothing", () => {
    expect(fuzzySearch(columns, "zzz")).toEqual([]);
  });
});
