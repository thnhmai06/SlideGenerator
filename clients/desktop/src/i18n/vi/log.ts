import type { SkippedColumn } from "@/daemon/contract";
import { formatCount, formatNumber } from "@/lib/format";
import { fileName } from "@/lib/paths";
import type { log as en } from "../en/log";

const skipped = (columns: SkippedColumn[]) =>
  columns.length ? ` (${columns.map((c) => `${c.column} ${c.error ? `bị lỗi ${c.error}` : "trống"}`).join(", ")})` : "";

const lines: typeof en.lines = {
  "Run.Started": (c) => `Bắt đầu lượt chạy: ${formatCount(c.worksheets)} worksheet`,
  "Run.Paused": () => "Đã tạm dừng lượt chạy",
  "Run.Resumed": () => "Đã tiếp tục lượt chạy",
  "Run.Stopped": () => "Đã dừng lượt chạy",
  "Run.Finished": (c) =>
    `Đã xong lượt chạy: ${[
      `${formatCount(c.worksheets)} worksheet`,
      c.warnings ? `${formatCount(c.warnings)} cảnh báo` : "",
      c.failed ? `${formatCount(c.failed)} lỗi` : "",
    ]
      .filter(Boolean)
      .join(", ")}`,
  "Run.NetworkLost": () => "Mất mạng, đang chờ mạng",
  "Run.NetworkBack": () => "Đã có mạng lại",
  "Workbook.Opened": (_, { workbook }) => `Đã mở ${workbook}`,
  "Worksheet.Waiting": () => "Đang chờ tới lượt",
  "Worksheet.Started": () => "Bắt đầu tạo",
  "Worksheet.Resumed": () => "Đã tiếp tục",
  "Worksheet.Paused": () => "Đã tạm dừng",
  "Worksheet.Stopped": () => "Đã dừng",
  "Worksheet.Read": (c) => `Đã đọc ${formatNumber(c.rows)} hàng`,
  "Worksheet.RowsChanged": (c) => `Số hàng đổi từ ${formatNumber(c.before)} thành ${formatNumber(c.after)}`,
  "Worksheet.StartedOver": () => "Không thấy các slide đã làm, làm lại từ slide 1",
  "Worksheet.SlideLinksRemoved": () => "Đã bỏ liên kết tới slide khác trong file mẫu",
  "Worksheet.Saved": (c) => `Đã lưu ${fileName(c.path)}`,
  "Worksheet.NothingToCreate": () => "Không có hàng nào, không tạo file",
  "Row.TextsFilled": (c) =>
    `Đã điền ${formatNumber(c.texts.length)} placeholder: ${c.texts.map((t) => `${t.placeholder} ← ${t.column}${skipped(t.skipped)}`).join(", ")}`,
  "Row.TextsMissing": (c) =>
    `Không có chữ cho ${formatNumber(c.texts.length)} placeholder, để trống: ${c.texts.map((t) => `${t.placeholder}${skipped(t.skipped)}`).join(", ")}`,
  "Picture.Placed": (c) =>
    `Đã đặt ảnh vào “${c.shape}”, lấy từ cột “${c.column}”${c.skipped.length ? ", không thấy khuôn mặt nên dùng cách cắt tiếp theo" : ""}`,
  "Picture.Recovered": (c, { causes }) => `Phải dùng cách khác để có ảnh cho “${c.shape}”: ${causes}`,
  "Picture.Missing": (c, { causes }) =>
    `Không có ảnh cho “${c.shape}”, ${c.usedFallback ? "dùng ảnh thay thế" : "giữ ảnh của file mẫu"}: ${causes || "các cột đều trống"}`,
  "Row.Done": (c) => `Đã tạo slide ${formatNumber(c.slide)}`,
};

export const log: typeof en = {
  lines,
  error: (problem) => `Lỗi: ${problem}`,
  again: (at) => `Tiếp tục lúc ${at}`,
  rows: {
    of: (sheet) => `Các hàng của ${sheet}`,
    name: (row) => `Hàng ${row}`,
    state: { Error: "Lỗi", Processing: "Đang xử lý", Done: "Xong" },
    stage: {
      None: "Đang xử lý",
      Downloading: "Đang tải ảnh",
      WaitingForNetwork: "Đang chờ mạng",
      CroppingImage: "Đang cắt ảnh",
      SavingSlide: "Đang lưu",
    },
    goTo: "Đến hàng",
    goToOf: (sheet) => `Đến hàng số mấy của ${sheet}`,
    range: (from, to) => (from ? `từ ${from} đến ${to}` : `/ ${to}`),
    notMade: (row) => `Hàng ${row} chưa được tạo.`,
    outside: (from, to) => `Chỉ có hàng ${from} đến ${to}.`,
  },
  box: {
    title: "Log",
    none: "Chưa có log",
    of: (name) => `Log của ${name}`,
    expand: "Nhấn để mở rộng",
    expandOf: (name) => `Nhấn để mở rộng log của ${name}`,
    fold: "Thu gọn",
    foldOf: (name) => `Thu gọn log của ${name}`,
    copy: "Sao chép log",
    copied: "Đã sao chép",
    level: { warn: "Cảnh báo", block: "Lỗi" },
    count: {
      warn: (count) => `${formatCount(count)} cảnh báo trong log`,
      block: (count) => `${formatCount(count)} lỗi trong log`,
    },
    goTo: (what) => `Tới ${what}`,
    jump: {
      warn: "Có cảnh báo trong log này. Bấm để tới từng cảnh báo.",
      block: "Có lỗi trong log này. Bấm để tới từng lỗi.",
    },
  },
};
