import type { Words } from "./en";
import { create } from "./vi/create";
import { log } from "./vi/log";
import { problems } from "./vi/problems";
import { rules } from "./vi/rules";

export const vi: Words = {
  shell: {
    navigation: "Chức năng chính",
    create: "Tạo mới",
    progress: "Tiến độ",
    results: "Kết quả",
    settings: "Cài đặt",
    about: "Giới thiệu",
    freshResults: "Có kết quả mới",
    updateWaiting: "Có bản cập nhật",
    theme: { light: "Sáng", dark: "Tối", system: "Hệ thống" },
    nextTheme: (now, next) => `Giao diện: ${now}. Bấm để chuyển sang ${next}.`,
  },
  common: { close: "Đóng", cancel: "Hủy", loading: "Đang tải", clearSearch: "Xóa ô tìm" },
  create,
  rules,
  log,
  problems,
  progress: { title: "Tiến độ", subtitle: "Theo dõi các lượt chạy đang được xử lý." },
  results: { title: "Kết quả", subtitle: "Xem lại các lượt chạy đã hoàn tất." },
};
