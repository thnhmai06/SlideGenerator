import type { Words } from "./en";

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
  common: { close: "Đóng", loading: "Đang tải" },
  create: { title: "Tạo mới", subtitle: "Bắt đầu lượt chạy tạo hàng loạt mới." },
  progress: { title: "Tiến độ", subtitle: "Theo dõi các lượt chạy đang được xử lý." },
  results: { title: "Kết quả", subtitle: "Xem lại các lượt chạy đã hoàn tất." },
};
