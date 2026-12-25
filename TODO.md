# Bàn giao cho agent tiếp theo

Ghi ngày 25/12/2026. Agent trước đã dừng; tệp này đủ để làm tiếp mà không cần lịch sử trò chuyện hay máy cũ. Xong mục nào
thì xóa mục đó; hết mục thì xóa tệp.

## Tình hình

- Daemon (.NET, `daemon/`) và app desktop (Tauri 2 + React, `clients/desktop/`) đều đã xong, đã merge vào `develop`
  (PR #32 đến #37). **Chưa có bản phát hành nào.**
- Làm việc trên `develop`. Nhánh mặc định `main` vẫn là mã cũ.
- Việc dở về mã: PR #38 và PR #42, xem mục riêng ở dưới.
- Kiến trúc, lệnh build, test và cách phát hành: `AGENTS.md`. Hợp đồng giữa app và daemon: `daemon/PROTOCOL.md`.

## Cách làm việc chủ dự án đã yêu cầu

- Trả lời bằng tiếng Việt có dấu, ngắn gọn. Chủ dự án không rành frontend, nên nói theo điều người dùng thấy.
- **Không tạo release, bản nháp hay tag** khi chưa được yêu cầu.
- Chủ dự án tự merge, trừ khi giao việc đó. Quyền tự merge trước đây chỉ dành cho 5 giai đoạn của app; hãy hỏi trước khi
  merge #38.
- Review diff trước mỗi commit (skill `/review` của gstack nếu có). Phần nào xong thì commit và push nhánh ngay. Tiêu đề PR là một câu
  bình thường, không có `feat:` hay `fix:`.
- Mọi chữ hiển thị nằm trong `clients/desktop/src/i18n`, tiếng Anh là mặc định, không viết trong component.
- Không đổi màu, cỡ, câu chữ hay thứ tự trên giao diện khi không ai yêu cầu. Tự thêm tùy chọn hay hành vi nào thì hỏi trước khi commit.
- Tránh lệnh xóa. Chỉ dùng nhiều agent khi được yêu cầu.
- Không ghi nội dung ô, mật khẩu hay địa chỉ tải thật vào log. Không commit `.env`.

## Môi trường trên cloud

- `dotnet restore` cần `GITHUB_USERNAME` và `GITHUB_TOKEN` có quyền đọc GitHub Packages. Thiếu `SYNCFUSION_LICENSE_KEY` thì chỉ
  ảnh xem trước có thêm dấu bản dùng thử.
- Khay, taskbar, thông báo và gói Windows, macOS không thử được trên cloud.

## Quyết định

- [ ] **Có phát hành 2.0.0 không, và khi nào?** Các bước ở mục *Releases* trong `AGENTS.md`. Nút chạy `release.yml` chỉ
  hiện khi tệp đã có trên `main`, nên phải merge PR #13 (`develop` → `main`) trước. Workflow này chưa chạy lần nào.
- [ ] **Có merge PR #13 sớm không?** Mọi cảnh báo bảo mật Dependabot và các PR #19, #20, #21 đều là của mã cũ trên `main`
  (`frontend/`, `backend/`). `develop` không còn hai thư mục đó, nên merge #13 xong thì đóng được các PR này.
- [ ] **Có ký gói không?** Hiện chưa ký, nên Windows và macOS sẽ cảnh báo khi mở lần đầu. Ký cần mua chứng chỉ.

## Xem lại, làm được trên cloud session

- [ ] **Chữ tiếng Anh** trong `clients/desktop/src/i18n/en/` (8 tệp). Bản tiếng Việt cùng tên ở `src/i18n/vi/`.
- [ ] **Tên người trong About**: `clients/desktop/src/features/about/`.
- [ ] **Chạy `/review` đầy đủ cho PR #35 và #36.** Lúc làm, hai PR này chỉ được tự đọc lại và chạy test, không review đủ bước.
- [ ] **CodeFactor**: các PR #35, #36, #37 còn kẹt trong hàng đợi của họ khi ghi tệp này. Lỗi đã biết sửa ở #37, nhưng chưa
  được CodeFactor xác nhận. Có thể còn hàm bị báo quá phức tạp.
- [ ] **PR #38, cắt bớt phần .NET không dùng: đang mở, chờ chọn cách khởi động (mục dưới).** Daemon Linux x64 giảm từ 216 còn 158 MB. Lỗi của hai gói
  Linux là do OpenCV đòi glibc 2.38; bản OpenCV 4.14 đóng lại trên Ubuntu 22.04 đã sửa xong, và cả 6 lượt `package-*` xanh.
- [ ] **PR #42**: chờ chủ dự án merge. Có OpenCV 4.14, tách CI, cách xử lý khi ảnh, chữ hay mạng gặp lỗi, và các quyết định ở mục dưới.

## Chủ dự án đã quyết ngày 25/12/2026

Đã hỏi từng điều agent trước tự chốt. Những điều không ghi ở đây được giữ nguyên.

- Ô thư mục lưu để trống, và trống lại sau mỗi lượt.
- Logo và icon nằm trong `assets/`; app và daemon chỉ có symlink.
- Linux đổi sáng/tối bằng cách mờ dần. Windows và macOS giữ vòng loang.
- Linux: khay xuất hiện sau khi app mở thì app vẫn dùng khay đó.
- PR chỉ sửa ghi chú cũng do chủ dự án merge. Agent không tự merge.

Còn phải làm:

- [ ] **PR #38: chọn cách bù thời gian khởi động.** Đo trên Linux x64: đầy đủ 1,3 giây (216 MB), đã cắt 2,1 giây (158 MB), đã cắt và biên
  dịch sẵn trừ các thư viện nặng 0,8 giây (194 MB). Cảnh báo của trình cắt đã bật lại và xem: phần của ta vô hại, còn 14 thư viện
  được liệt kê khi đóng gói. Bản cắt cho kết quả giống hệt bản đầy đủ.
- [ ] **macOS: chủ dự án muốn bàn sau, đừng tự làm.** Ý đã nêu: không ẩn xuống khay, nút đóng làm như Quit và có hỏi, Quit ở Dock
  là thoát thật chứ không để daemon chạy tiếp. Tauri không trả lời câu hỏi thoát của macOS (`applicationShouldTerminate`),
  nên phải tự thêm phần đó.

## Phải thử trên máy thật

Gói nằm trong mục *Artifacts* của lượt chạy `Package` mới nhất trên GitHub Actions, giữ 7 ngày.

- [ ] **Linux có card đồ họa**: đổi sáng/tối vài lần. Đã thử với WebKitGTK 2.52.6 trên máy ảo không có đồ họa.
- [ ] **Windows**, chưa ai mở thử: giải nén `SlideFiller-win-x64-Portable.zip`, mở `SlideFiller.exe` ở thư mục ngoài cùng.
  Xem khay, tiến độ trên taskbar, bấm vào thông báo, thoát khi đang chạy.
- [ ] **macOS**, chưa ai mở thử: như trên, thêm Cmd+Q khi đang chạy.
- [ ] **Linux**: cửa sổ có bị trắng không? Phiên KDE ảo bị trắng nếu không đặt `WEBKIT_DISABLE_DMABUF_RENDERER=1`; máy thật
  thì chưa biết.
- [ ] **PowerPoint**: mở một kết quả có bảng, biểu đồ và SmartArt, xem có bị đòi sửa tệp không. Bộ mẫu thứ hai này chưa được mở.
- [ ] **Cập nhật từ GitHub**: mới thử bước cài trên Linux với gói đặt sẵn bằng tay. Bước tải về, và cài với daemon đã cắt
  bớt, chỉ thử được khi có hai bản phát hành.
- [ ] **Cắt theo khuôn mặt với daemon đã cắt bớt** (PR #38), dùng ảnh có khuôn mặt thật. Test tự động chỉ dùng ảnh không có mặt.
