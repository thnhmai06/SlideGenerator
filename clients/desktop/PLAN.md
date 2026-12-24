# Kế hoạch app desktop SlideFiller

Đã duyệt, 2026-12-24. Hợp đồng với daemon là `daemon/PROTOCOL.md`. Giao diện chuẩn là prototype trong
artifact "SlideFiller Design System", phiên bản `1798123415-d36b`.

## Quyết định từ phỏng vấn ngày 2026-12-24

| Việc | Quyết định |
|---|---|
| Cài đặt Giao diện | File JSON riêng của app trong `SlideFiller/Settings/`, cạnh file của daemon |
| Thoát | Mọi đường thoát (X khi tắt khay, Thoát ở khay) đều hỏi "Tạm dừng N lượt và thoát?" khi còn lượt chạy, rồi gửi `daemon.shutdown` |
| Thu xuống khay | Mỗi lần mở app, lần thu đầu tiên có thông báo; các lần sau trong cùng lần mở thì không |
| Thông báo | Lỗi đầu tiên của một lần chạy, rồi một tổng kết khi lượt không còn gì chạy. Không gửi khi cửa sổ đang focus |
| Mở app lần hai | Đưa cửa sổ đang có ra trước |
| Thanh tiêu đề | Của hệ điều hành |
| CSS | Mang token và CSS của prototype sang, gỡ Tailwind, shadcn, Lucide |
| Ngôn ngữ | Tiếng Anh là mặc định, không theo ngôn ngữ máy. Mọi chữ hiển thị nằm trong từ điển `src/i18n`, không viết trong component. Từ điển vi và en từ đầu; bạn duyệt bảng tiếng Anh một lần ở cuối |
| Test | Storybook cho giao diện, Playwright (Chromium + daemon thật) cho tích hợp, `cargo test` cho Rust |
| Hệ điều hành | Windows, Linux, macOS, mỗi hệ x64 và arm64. Tôi thử tay trên KDE, bạn thử Windows, macOS chưa thử tay |
| Đóng gói | Velopack trong đợt này, chưa ký số, có hướng dẫn mở app. App và daemon cùng số 2.0.0 |
| Workflow phát hành | Chạy tay cho release nháp; tự chạy khi release được công khai mà chưa có gói |
| Giao code | Mỗi giai đoạn một PR vào `develop`; 2–3 agent Sonnet song song, mỗi agent một worktree |

## Cách các phần nối với nhau

```mermaid
flowchart LR
    UI["React: features"] --> S["State + client của daemon (TypeScript)"]
    S --> P["Platform"]
    P --> T["Tauri (Rust): app thật"]
    P --> B["Cầu nối WebSocket: Playwright"]
    P --> F["Daemon giả: Storybook"]
    T --> D["daemon qua pipe"]
    B --> D
```

Rust chỉ làm việc mà web không làm được: mở pipe, đóng và mở khung tin, khởi động daemon, nối lại, đọc file log, chọn
file, file cài đặt, khay, taskbar, thông báo. Nó chuyển tin đi mà không hiểu nội dung.

TypeScript giữ toàn bộ logic: kiểu của hợp đồng, revision, cây lượt chạy, bản nháp, câu chữ. Nhờ vậy Playwright chạy
đúng phần logic của app thật, và cầu nối chỉ dành cho test nên vẫn nhỏ.

`Platform` có ba bản thật sự được dùng (Tauri, cầu nối, giả) nên đáng là một interface.

Thư mục trong `clients/desktop/src`: `app/`, `features/{create,progress,results,settings,about}/`, `components/ui/`,
`daemon/`, `platform/`, `i18n/`, `lib/`. Các feature không import lẫn nhau. Phần cây dùng chung của Tiến độ và Kết quả
nằm ngoài hai feature đó.

## Kết quả thử nhanh, 2026-12-24, trên Linux KDE Wayland

App thử (Tauri 2.13, `linux-ksni`) và daemon thật được gói bằng Velopack 1.2.161 thành một AppImage khoảng 107 MB.

| Mục | Kết quả |
|---|---|
| Khay, click trái vào khay | Được, cần tính năng `linux-ksni` |
| Mở app lần hai | Được, app đang chạy nhận được tín hiệu |
| Daemon ở thư mục con `daemon/` của gói | Được, và đường dẫn mà Velopack tìm trên Windows, macOS cũng chấp nhận (đọc mã nguồn, chưa chạy) |
| App chết đột ngột | Daemon vẫn chạy, thư mục AppImage còn đó |
| Cập nhật 1.0.0 lên 1.0.1 | Được: tải, tắt daemon, thay file, tự mở lại |
| Click thông báo | Plugin hỗ trợ cả ba hệ (đọc mã nguồn 2.8.1). Windows chỉ báo khi thông báo còn trên màn hình, không báo từ Action Center. Chưa bấm thử |
| Tiến độ taskbar trên KDE | Tauri trả `Ok` nhưng không làm gì vì thiếu `libunity`. Tự phát tín hiệu D-Bus `com.canonical.Unity.LauncherEntry` thì hiện đúng, với điều kiện có file `.desktop` khớp với cửa sổ |

Máy đóng gói Linux cần `squashfs-tools`. File `.desktop` nằm ngoài thư mục của app nên việc tạo nó phải hỏi trước, ở giai đoạn 4.

## Giai đoạn

Mỗi giai đoạn viết test trước. Trước mỗi commit chạy `/review`. PR chỉ mở khi mọi kiểm tra đều xanh.

### 1. Nền tảng

1. Thử nhanh các chỗ rủi ro, code bỏ đi sau khi thử: khay, taskbar và click thông báo trên KDE; gói Velopack chứa app
   và daemon, trong đó daemon nằm ở thư mục con vì hai file chạy cùng tên `SlideFiller`.
   → kiểm tra: ghi kết quả từng mục vào file này, đổi kế hoạch nếu có mục không được.
2. Token, font, icon, component dùng chung và story của chúng.
   → kiểm tra: test Storybook, sáng và tối, a11y, ảnh so với prototype.
3. Kiểu của hợp đồng, đọc đúng mọi mẫu trong `daemon/tests/fixtures/protocol`.
   → kiểm tra: test đỏ khi daemon đổi hợp đồng mà app chưa đổi.
4. Kết nối ở Rust, khởi động daemon, nối lại, đồng bộ theo revision.
   → kiểm tra: `cargo test`; Playwright tắt daemon giữa chừng, app tự nối lại và cây khớp `run.list`.
5. Khung app: 3 tab, splash, skeleton, theme, ngôn ngữ, file cài đặt, một app duy nhất, phím tắt.
6. CI cho app trên cả 6 runner.

### 2. Tạo mới

Hộp workbook 5 bước, bản nháp, chép thiết lập, compile, chạy, hỏi khi ghi đè.
→ kiểm tra: các dòng "Input", "Amount", "Counts" trong danh sách UX cần test, mỗi dòng thành một story hoặc một spec.

### 3. Tiến độ và Kết quả

Cây 4 cấp, kéo thứ tự, chọn nhiều, tìm và lọc, log đọc từ file, câu chữ cho mọi loại problem và mọi loại dòng log.
→ kiểm tra: chạy lượt thật với daemon thật: tạm dừng, tiếp tục, dừng, xóa, daemon chết giữa chừng, hai client cùng mở.

### 4. Cài đặt, Giới thiệu và hệ điều hành

Hai dialog, luồng cập nhật, khay, taskbar, tiêu đề cửa sổ, thông báo, mọi đường thoát.
→ kiểm tra: quy tắc gộp thông báo và quy tắc thoát có unit test; thử tay trên KDE có ảnh; danh sách thử cho Windows.

### 5. Sẵn sàng phát hành

**Dừng ở mức sẵn sàng (bạn quyết định 2026-12-24): không tạo release, bản nháp hay tag nào.** Việc phát hành do bạn làm.

Đóng gói 6 bản, workflow phát hành, ghi chú lấy từ `CHANGELOG.md`, hướng dẫn mở app chưa ký, cập nhật `AGENTS.md`.
→ kiểm tra: cập nhật thật giữa hai bản đóng gói từ một nguồn cục bộ trên Linux; gói Windows do bạn thử.

## Điều tôi tự chọn, bạn đã duyệt

1. Bỏ TanStack Router: app chỉ có 3 tab và không có URL, trạng thái tab nằm trong store.
2. Bản nháp Tạo mới lưu trong `localStorage` của webview (bạn quyết định). Mật khẩu workbook không được ghi vào nháp, mở
   lại thì hỏi lại, giống prototype.
3. Máy Linux không có khay (như GNOME mặc định): nút X thoát app thay vì ẩn vào chỗ không mở lại được.
4. Lần chạy mới tính lại từ đầu cho thông báo khi người dùng tiếp tục một lượt đã dừng hẳn.
5. Bản cập nhật được báo một lần cho mỗi phiên bản.
6. Tắt máy hay đăng xuất thì không hỏi; daemon tự tạm dừng và lưu.
7. File này bị xóa ở PR cuối; những gì còn giá trị chuyển vào `AGENTS.md`.

## Rủi ro đã biết

- Cập nhật khi app và daemon chung một gói chưa ai thử (đã ghi trong `AGENTS.md`). Vì thế nó được thử ngay ở giai đoạn 1.
- AppImage gỡ thư mục của mình khi app chết đột ngột, trong khi daemon có thể còn chạy từ đó. Cần xem ở bước thử nhanh.
- Playwright chạy Chromium, còn app thật trên Linux và macOS dùng WebKit. Khác biệt hiển thị chỉ thấy khi thử app thật.
