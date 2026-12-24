import type { Words } from "../en";

export const desktop: Words["desktop"] = {
  slides: (made) => `${made} slide…`,
  tray: { show: "Hiện cửa sổ", hide: "Ẩn cửa sổ", quit: "Thoát" },
  hint: { title: "SlideFiller vẫn đang chạy", body: "Mở lại từ khay hệ thống. Các lượt chạy vẫn tiếp tục." },
  failed: {
    title: (worksheet) => `${worksheet} đã dừng`,
    body: (run, reason) => `${reason} Các worksheet khác của ${run} vẫn chạy tiếp.`,
  },
  ended: {
    done: (run) => `${run} đã hoàn thành`,
    failed: (run) => `${run} kết thúc có lỗi`,
    body: (slides, files) =>
      `${slides.toLocaleString("vi")} slide trong ${files.toLocaleString("vi")} bài trình chiếu.`,
    failures: (count) => `${count.toLocaleString("vi")} worksheet bị lỗi.`,
    warnings: (count) => `${count.toLocaleString("vi")} cảnh báo cần xem.`,
  },
  update: {
    available: (version) => `Đã có SlideFiller ${version}`,
    availableBody: "Mở Giới thiệu để tải về.",
    ready: (version) => `SlideFiller ${version} đã sẵn sàng`,
    readyBody: "Khởi động lại ứng dụng để hoàn tất cập nhật.",
  },
  leave: {
    title: (runs) => `Tạm dừng ${runs.toLocaleString("vi")} lượt chạy và thoát?`,
    restartTitle: (runs) => `Tạm dừng ${runs.toLocaleString("vi")} lượt chạy và khởi động lại?`,
    kept: "Các lượt chạy được tạm dừng, không mất việc.",
    later: "Lần sau mở ứng dụng, bạn tiếp tục chúng trong Tiến độ.",
    confirm: "Tạm dừng và thoát",
    restart: "Tạm dừng và khởi động lại",
    stopping: "Đang lưu lại công việc…",
    restarting: "Ứng dụng sẽ tự khởi động lại sau giây lát.",
  },
};
