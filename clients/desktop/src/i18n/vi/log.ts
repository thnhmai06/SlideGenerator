import { formatCount, formatNumber } from "@/lib/format";
import { fileName } from "@/lib/paths";
import type { log as en } from "../en/log";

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
  "Row.TextsFilled": (c) => `Đã điền ${formatNumber(c.count)} placeholder`,
  "Picture.Placed": (c) => `Đã đặt ảnh vào “${c.shape}”, lấy từ cột “${c.column}”`,
  "Picture.Missing": (c, { causes }) =>
    `Không có ảnh cho “${c.shape}”, ${c.usedFallback ? "dùng ảnh thay thế" : "giữ ảnh của file mẫu"}: ${causes}`,
  "Row.Done": (c) => `Đã tạo slide ${formatNumber(c.slide)}`,
};

export const log: typeof en = {
  lines,
  error: (problem) => `Lỗi: ${problem}`,
  again: (at) => `Tiếp tục lúc ${at}`,
};
