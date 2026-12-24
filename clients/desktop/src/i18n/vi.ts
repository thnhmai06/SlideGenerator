/** Every text people read, in Vietnamese. `en.ts` has the same shape, so a missing sentence does not compile. */
export const vi = {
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
    nextTheme: (now: string, next: string) => `Giao diện: ${now}. Bấm để chuyển sang ${next}.`,
  },
  common: { close: "Đóng", loading: "Đang tải" },
  create: { title: "Tạo mới", subtitle: "Bắt đầu lượt chạy tạo hàng loạt mới." },
  progress: { title: "Tiến độ", subtitle: "Theo dõi các lượt chạy đang được xử lý." },
  results: { title: "Kết quả", subtitle: "Xem lại các lượt chạy đã hoàn tất." },
};

export type Words = typeof vi;
