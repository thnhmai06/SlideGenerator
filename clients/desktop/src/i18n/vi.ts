import type { Words } from "./en";
import { about } from "./vi/about";
import { create } from "./vi/create";
import { desktop } from "./vi/desktop";
import { log } from "./vi/log";
import { problems } from "./vi/problems";
import { rules } from "./vi/rules";
import { runs } from "./vi/runs";
import { settings } from "./vi/settings";

export const vi: Words = {
  shell: {
    navigation: "Chức năng chính",
    create: "Tạo mới",
    progress: "Tiến độ",
    results: "Kết quả",
    settings: "Cài đặt",
    about: "Giới thiệu",
    docs: "Hướng dẫn sử dụng",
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
  runs,
  settings,
  about,
  desktop,
};
