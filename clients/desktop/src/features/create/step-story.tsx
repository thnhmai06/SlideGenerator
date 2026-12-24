import { type ComponentType, useEffect, useState } from "react";
import type { SlideSummary } from "@/daemon/contract";
import type { Language } from "@/services/preferences";
import { withServices } from "@/services/story-services";
import { type Book, usable } from "./draft";
import { useBook, useDraft, useDraftState } from "./draft-context";

export const COLUMNS = ["Họ tên", "Lớp", "Điểm", "Ảnh", "Ảnh cũ"];

const shape = (name: string, x: number, y: number, width: number, height: number) => ({ name, x, y, width, height });
export const slide = (index: number, more: Partial<SlideSummary> = {}): SlideSummary => ({
  slide: index,
  width: 1280,
  height: 720,
  placeholders: ["Họ tên", "Xếp loại"],
  notePlaceholders: ["GhiChu"],
  shapes: [shape("Khung ảnh", 80, 120, 400, 480), shape("Logo", 360, 80, 240, 160)],
  ...more,
});

const PICTURE = `data:image/svg+xml,${encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" width="16" height="9"><rect width="16" height="9" fill="#e4e4e7"/></svg>')}`;

type Options = { language?: Language; slides?: SlideSummary[]; fails?: boolean };

/** The services of a step story. `previews` collects the slides whose pictures were asked for. */
export function stepServices({ language, slides = [slide(1), slide(2), slide(3)], fails }: Options = {}) {
  const previews: number[] = [];
  const decorator = withServices({
    language,
    files: {
      modified: async (paths) => paths.map(() => 1),
      pick: async ({ extensions }) => [extensions.includes("png") ? "/home/user/khung.png" : "/home/user/Mau.pptx"],
    },
    replies: {
      "document.workbook.summarize": () => ({ sheets: [{ name: "Lop10A", rows: 32, headers: COLUMNS }] }),
      "document.template.summarize": () => (fails ? undefined : { slides }),
      "document.template.previewSlides": (body: { slides: number[] }) => {
        previews.push(...body.slides);
        return body.slides.map((index) => ({ slide: index, path: PICTURE, error: null }));
      },
      "generation.compile": () => ({ problems: [], worksheets: [] }),
    },
    prepare: () => {
      localStorage.clear();
      previews.length = 0;
    },
  });
  return { decorator, previews };
}

/** Draws one step for a workbook with a template, as the screen does. */
export function StepHost({
  step: Step,
  template = "/home/user/Mau.pptx",
  arrange,
}: {
  step: ComponentType<{ book: Book }>;
  /** `null`: no template is chosen. */
  template?: string | null;
  /** Changes the workbook once, after its files were read. */
  arrange?: (book: Book) => Book;
}) {
  const draft = useDraft();
  const id = useDraftState((state) => state.draft.books[0]?.id);
  const book = useBook(id ?? "");
  const [arranged, setArranged] = useState(!arrange);
  useEffect(() => {
    if (draft.store.getState().draft.books.length) return;
    draft.addBooks(["/home/user/DiemHK2.xlsx"]);
    if (template) draft.setTemplate(draft.store.getState().draft.books[0].id, template);
  }, [draft, template]);
  useEffect(() => {
    if (arranged || !book || book.reading || !usable(book)) return;
    draft.changeBook(book.id, arrange as (book: Book) => Book);
    setArranged(true);
  }, [arranged, arrange, book, draft]);
  return (
    <div className="kit" style={{ padding: 16, width: 900 }}>
      {book && arranged && !book.reading ? <Step book={book} /> : null}
    </div>
  );
}
