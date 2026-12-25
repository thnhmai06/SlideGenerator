# Việc còn chờ quyết định và xem lại

Ghi ngày 25/12/2026, sau khi giao diện desktop xong và nằm trong `develop` (PR #32 đến #37). Chưa có bản phát hành nào.
Xong mục nào thì xóa mục đó; hết mục thì xóa tệp này.

Với agent: đọc `AGENTS.md` trước. Các mục "Quyết định" cần chủ dự án trả lời, đừng tự chọn. Không tạo release, bản nháp hay
tag khi chưa được yêu cầu.

## Quyết định

- [ ] **Có phát hành 2.0.0 không, và khi nào?** Các bước ở mục *Releases* trong `AGENTS.md`. Nút chạy `release.yml` chỉ
  hiện khi tệp đã có trên `main`, nên phải merge PR #13 (`develop` → `main`) trước. Workflow này chưa chạy lần nào.
- [ ] **Có merge PR #13 sớm không?** Mọi cảnh báo bảo mật Dependabot và các PR #19, #20, #21 đều là của mã cũ trên `main`
  (`frontend/`, `backend/`). `develop` không còn hai thư mục đó, nên merge #13 xong thì đóng được các PR này.
- [ ] **Có ký gói không?** Hiện chưa ký, nên Windows và macOS sẽ cảnh báo khi mở lần đầu. Ký cần mua chứng chỉ.
- [ ] **macOS: thoát từ menu của Dock không hỏi gì**, và daemon chạy tiếp tới khi xong lượt. Chấp nhận hay sửa?
- [ ] **Linux: app mở trước khi khay của desktop sẵn sàng thì không có khay** cho tới lần mở sau. Chấp nhận hay sửa?

## Xem lại, làm được trên cloud session

- [ ] **Chữ tiếng Anh** trong `clients/desktop/src/i18n/en/` (8 tệp). Bản tiếng Việt cùng tên ở `src/i18n/vi/`.
- [ ] **Tên người trong About**: `clients/desktop/src/features/about/`.
- [ ] **Chạy `/review` đầy đủ cho PR #35 và #36.** Lúc làm, hai PR này chỉ được tự đọc lại và chạy test, không review đủ bước.
- [ ] **CodeFactor**: các PR #35, #36, #37 còn kẹt trong hàng đợi của họ khi ghi tệp này. Lỗi đã biết sửa ở #37, nhưng chưa
  được CodeFactor xác nhận. Có thể còn hàm bị báo quá phức tạp.
- [ ] **PR #38, cắt bớt phần .NET không dùng: đang để mở, chưa merge.** Daemon Linux x64 giảm từ 216 còn 158 MB.
  - Hai gói `package-linux-*` hỏng ở bước tự kiểm (`e2e/package.spec.ts`): lượt chạy xong nhưng có 2 cảnh báo thay vì 0.
    Gói macOS arm64 qua. Ba gói còn lại chưa có kết quả khi ghi dòng này.
  - Nghi do OpenCV chứ không do cắt bớt, **chưa kiểm chứng**: `libOpenCvSharpExtern.so` đòi glibc 2.38, mà hai gói Linux
    đóng trên Ubuntu 22.04 (glibc 2.35). Nếu đúng thì cắt ảnh theo khuôn mặt không chạy trên mọi Linux có glibc cũ hơn
    2.38, kể cả với daemon chưa cắt.
  - Thử tiếp: chạy `e2e/package.spec.ts` với daemon **chưa cắt** trên Ubuntu 22.04 (biến `SLIDEFILLER_DAEMON`). Vẫn 2 cảnh
    báo là đúng do OpenCV.
  - Nếu đúng, chọn một: build lại OpenCV trên Ubuntu 22.04 ở repo `SlideGenerator.OpenCvSharp`
    (`slidegenerator-runtimes.yml` đang dùng 24.04), hoặc đóng gói Linux trên 24.04 và bỏ hỗ trợ các bản Linux cũ hơn.
  - Chỉ merge khi cả 6 lượt `package-*` xanh.

## Agent đã tự chốt, chờ bạn duyệt

Những điều này đã nằm trong `develop` (trừ mục ghi PR #38) nhưng bạn chưa duyệt từng điều. Đồng ý thì xóa dòng, không thì ghi
cách bạn muốn. Danh sách gom từ các PR, commit và kế hoạch cũ, nên có thể thiếu lựa chọn nhỏ về hiển thị.

**Cách app chạy**

- [ ] Thư mục lưu mặc định là `Documents/SlideFiller`.
- [ ] Chọn điền ghi chú hay không theo **từng workbook**. Vì vậy hợp đồng với daemon đổi: `fillNotes` chuyển từ cả yêu cầu
  xuống từng `mapping` (PR #33).
- [ ] App không tự cài bản cập nhật khi daemon còn chạy, để không cắt ngang lượt chạy. Bản đang chờ được cài ở lần mở sau, hoặc
  khi bấm Restart trong About.
- [ ] Linux: đổi sáng/tối không có hiệu ứng loang, vì hiệu ứng này làm sập WebKitGTK và để lại cửa sổ trắng.
- [ ] Linux: bản AppImage tự thêm mục vào menu ứng dụng. Taskbar cần mục đó để hiện icon và tiến độ.
- [ ] Kết quả: lượt vừa xong trong lúc bạn đang xem thì đứng yên tại chỗ, chưa chuyển nhóm.
- [ ] Từ chối kết nối nếu pipe thuộc về người dùng khác trên máy, vì dữ liệu gửi đi có thể chứa mật khẩu.
- [ ] Icon app lấy từ `assets/logo/ico/app-icon.svg`, thay cho logo mặc định của Tauri.

**Mã nguồn và phát hành**

- [ ] Tiến độ và Kết quả dùng chung một phần mã, `features/runs`, thay vì hai feature riêng như kế hoạch.
- [ ] Kéo thả thứ tự tự làm bằng pointer events, vì cửa sổ Tauri chặn kéo thả của HTML5 trên Windows.
- [ ] Gói Linux đóng trên Ubuntu 22.04 để chạy được trên nhiều bản Linux cũ. Liên quan tới lỗi của PR #38 ở trên.
- [ ] Gói đóng thử trên CI chỉ giữ 7 ngày.
- [ ] PR #37: tách 5 hàm dài của daemon và gộp 69 selector CSS trùng để hết lỗi CodeFactor.
- [ ] PR #38: chỉ cắt .NET và thư viện có khai báo hỗ trợ, tắt cảnh báo của trình cắt, và thay bằng một test chạy daemon thật
  trước khi đóng gói.
- [ ] PR #39, #40 và PR thêm mục này chỉ sửa `TODO.md`, nên được merge mà không đợi CI.

**Đã có trong kế hoạch bạn duyệt ngày 24/12/2026** (ghi lại để tra, không cần duyệt lại)

- Bỏ TanStack Router, tab nằm trong store.
- Linux không có khay thì nút X thoát app thay vì ẩn cửa sổ.
- Tiếp tục một lượt đã dừng hẳn thì thông báo được tính lại từ đầu.
- Mỗi phiên bản cập nhật chỉ báo một lần.
- Tắt máy hay đăng xuất thì không hỏi; daemon tự tạm dừng và lưu.

## Phải thử trên máy thật

Gói nằm trong mục *Artifacts* của lượt chạy `Package` mới nhất trên GitHub Actions, giữ 7 ngày.

- [ ] **Windows**, chưa ai mở thử: giải nén `SlideFiller-win-x64-Portable.zip`, mở `SlideFiller.exe` ở thư mục ngoài cùng.
  Xem khay, tiến độ trên taskbar, bấm vào thông báo, thoát khi đang chạy.
- [ ] **macOS**, chưa ai mở thử: như trên, thêm Cmd+Q khi đang chạy.
- [ ] **Linux**: cửa sổ có bị trắng không? Phiên KDE ảo bị trắng nếu không đặt `WEBKIT_DISABLE_DMABUF_RENDERER=1`; máy thật
  thì chưa biết.
- [ ] **PowerPoint**: mở một kết quả có bảng, biểu đồ và SmartArt, xem có bị đòi sửa tệp không. Bộ mẫu thứ hai này chưa được mở.
- [ ] **Cập nhật từ GitHub**: mới thử bước cài trên Linux với gói đặt sẵn bằng tay. Bước tải về, và cài với daemon đã cắt
  bớt, chỉ thử được khi có hai bản phát hành.
- [ ] **Cắt theo khuôn mặt với daemon đã cắt bớt** (PR #38), dùng ảnh có khuôn mặt thật. Test tự động chỉ dùng ảnh không có mặt.
