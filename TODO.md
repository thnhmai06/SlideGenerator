# Bàn giao cho agent tiếp theo

Ghi ngày 25/12/2026. Agent trước đã dừng; tệp này đủ để làm tiếp mà không cần lịch sử trò chuyện hay máy cũ. Xong mục nào
thì xóa mục đó; hết mục thì xóa tệp.

## Tình hình

- Daemon (.NET, `daemon/`) và app desktop (Tauri 2 + React, `clients/desktop/`) đều đã xong, đã merge vào `develop`
  (PR #32 đến #43). **Chưa có bản phát hành nào.**
- Làm việc trên `develop`. Nhánh mặc định `main` vẫn là mã cũ.
- CI: `ci.yml` chạy Daemon (C#) và Desktop (Rust, TypeScript) song song, rồi Integration. Nhánh chỉ chạy Windows và Linux x64;
  `develop` chạy đủ 6 hệ, nên sau mỗi lần merge phải xem lại Mac và arm64.
- Kiến trúc, lệnh build, test và cách phát hành: `AGENTS.md`. Hợp đồng giữa app và daemon: `daemon/PROTOCOL.md`.

## Cách làm việc chủ dự án đã yêu cầu

- Trả lời bằng tiếng Việt có dấu, ngắn gọn. Chủ dự án không rành frontend, nên nói theo điều người dùng thấy.
- **Không tạo release, bản nháp hay tag** khi chưa được yêu cầu.
- Chủ dự án tự merge, trừ khi giao việc đó. Quyền tự merge trước đây chỉ dành cho 5 giai đoạn của app.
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

- [ ] **Test lúc đỏ lúc xanh**: `Connect_BrokenFrameThenDrop_LeavesNoUnobservedException` đỏ một lần trên Windows arm64 (commit
  `316d322e`, `ConnectionLostException`). Test đếm cả lỗi của các test chạy cùng lúc; chưa rõ lỗi đến từ daemon hay từ test khác.
- [ ] **Kết quả CodeQL của app**: TypeScript và Rust mới được quét, chưa ai đọc danh sách ở *Security → Code scanning*.
- [ ] **Chữ tiếng Anh** trong `clients/desktop/src/i18n/en/` (8 tệp). Bản tiếng Việt cùng tên ở `src/i18n/vi/`.
- [ ] **Tên người trong About**: `clients/desktop/src/features/about/`.
- [ ] **Chạy `/review` đầy đủ cho PR #35 và #36.** Lúc làm, hai PR này chỉ được tự đọc lại và chạy test, không review đủ bước.
- [ ] **CodeFactor**: các PR #35, #36, #37 còn kẹt trong hàng đợi của họ khi ghi tệp này. Lỗi đã biết sửa ở #37, nhưng chưa
  được CodeFactor xác nhận. Có thể còn hàm bị báo quá phức tạp.

## Chủ dự án đã quyết ngày 25/12/2026

Đã hỏi từng điều agent trước tự chốt. Những điều không ghi ở đây được giữ nguyên.

- Ô thư mục lưu để trống, và trống lại sau mỗi lượt.
- Logo và icon nằm trong `assets/`; app và daemon chỉ có symlink.
- Linux đổi sáng/tối bằng cách mờ dần. Windows và macOS giữ vòng loang.
- Linux: khay xuất hiện sau khi app mở thì app vẫn dùng khay đó.
- PR chỉ sửa ghi chú cũng do chủ dự án merge. Agent không tự merge.
- Thoát app trên cả ba hệ: tạm dừng, lưu rồi thoát, không hỏi. Khởi động lại để cập nhật cũng vậy.
- Nút X ẩn cửa sổ: Windows và Linux xuống khay, macOS xuống Dock (không có icon trên thanh menu). Không ẩn được, hoặc đã tắt
  tùy chọn đó, thì X là thoát.

- CI: test Daemon và Desktop riêng, cả hai không đỏ mới chạy Integration. Sửa `assets/` thì không chạy test.
- Gói chỉ được đóng khi có người yêu cầu hoặc khi phát hành, không chạy theo push.
- Bỏ Qodana và danh sách nhà tài trợ. CodeQL quét thêm TypeScript và Rust, chỉ sau khi merge.
- Mọi icon nằm chung trong `assets/logo/icons`.

## Phải thử trên máy thật

Gói nằm trong mục *Artifacts* của lượt chạy `Package` trên GitHub Actions, giữ 7 ngày. Lượt mới nhất (`316d322e`) làm trước PR #43,
nên muốn thử cách thoát mới thì phải chạy `Package` lại trên `develop`.

- [ ] **Linux có card đồ họa**: đổi sáng/tối vài lần. Đã thử với WebKitGTK 2.52.6 trên máy ảo không có đồ họa.
- [ ] **Windows**, chưa ai mở thử: giải nén `SlideFiller-win-x64-Portable.zip`, mở `SlideFiller.exe` ở thư mục ngoài cùng.
  Xem khay, tiến độ trên taskbar, bấm vào thông báo, thoát khi đang chạy.
- [ ] **macOS**, chưa ai mở thử: như trên, trừ khay. Khi đang có lượt chạy, thử nút đỏ rồi bấm icon ở Dock để mở lại;
  thoát bằng Cmd+Q và bằng Quit ở Dock, mở lại thì lượt phải là "Tạm dừng".
- [ ] **Linux**: cửa sổ có bị trắng không? Phiên KDE ảo bị trắng nếu không đặt `WEBKIT_DISABLE_DMABUF_RENDERER=1`; máy thật
  thì chưa biết.
- [ ] **PowerPoint**: mở một kết quả có bảng, biểu đồ và SmartArt, xem có bị đòi sửa tệp không. Bộ mẫu thứ hai này chưa được mở.
- [ ] **Cập nhật từ GitHub**: mới thử bước cài trên Linux với gói đặt sẵn bằng tay. Bước tải về, và cài với daemon đã cắt
  bớt, chỉ thử được khi có hai bản phát hành.
- [ ] **Cắt theo khuôn mặt với daemon đã cắt bớt** (PR #38), dùng ảnh có khuôn mặt thật. Test tự động chỉ dùng ảnh không có mặt.
