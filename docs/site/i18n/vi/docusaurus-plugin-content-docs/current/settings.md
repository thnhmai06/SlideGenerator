---
title: Cài đặt
---

Mở cài đặt bằng nút bánh răng ở góc trên bên phải hoặc nhấn <kbd>Ctrl</kbd>+<kbd>,</kbd>.

![Cửa sổ cài đặt](/img/vi/settings.png)

## Cửa sổ cài đặt {#settings-window}

Bên trái là các nhóm. Dấu chấm cạnh một nhóm cho biết nhóm đó có thay đổi chưa lưu. Bên phải là các mục của nhóm.

| Nút | Chức năng |
|---|---|
| **Lưu** | Áp dụng các thay đổi, kể cả với lượt chạy đang diễn ra |
| **Hủy thay đổi** | Quay về những gì đã lưu |
| **Khôi phục về mặc định** | Đưa mạng, hiệu năng và xem trước về mặc định, sau khi hỏi lại |

Các mục trong **Giao diện** có hiệu lực ngay, không cần **Lưu**. Nếu bạn đóng cửa sổ khi còn thay đổi, ứng dụng hỏi có lưu không. Số không hợp lệ được đánh dấu, kèm lý do bên dưới.

## Giao diện {#appearance}

| Cài đặt | Mặc định | Ý nghĩa |
|---|---|---|
| **Ngôn ngữ** | English | Tiếng Anh hoặc tiếng Việt |
| **Màu giao diện** | Hệ thống | **Sáng**, **Tối**, hoặc **Hệ thống** để theo máy của bạn. Nút ở góc trên bên phải của ứng dụng cũng đổi được mục này |
| **Đóng xuống khay**, trên macOS là **Đóng xuống Dock** | Bật | Đóng cửa sổ thì [ứng dụng vẫn chạy](controls.md#closed-window-and-exit) |

Nếu hệ thống không có khay, mục cuối bị tắt và không đổi được.

## Mạng {#network}

### Thử lại {#retries}

| Cài đặt | Mặc định | Ý nghĩa |
|---|---|---|
| **Số lần thử lại** | 3 | Mỗi ảnh tải lỗi được thử lại bao nhiêu lần. 0 là không thử lại |
| **Chờ tải xuống** | 30 giây | Chờ bao lâu khi máy chủ không gửi gì. Tối thiểu 1 |
| **Chờ thử lại** | 16 giây | Thời gian chờ lâu nhất trước lần thử tiếp theo. 0 là thử lại ngay |

### Tải xuống {#downloads}

| Cài đặt | Mặc định | Ý nghĩa |
|---|---|---|
| **Kích thước ảnh tối đa** | 50 MB | Ảnh lớn hơn bị bỏ qua. 0 là không giới hạn |
| **Tốc độ tải tối đa** | 0 | Cho tất cả lượt tải ảnh cộng lại, tính bằng KB/giây. 0 là không giới hạn |

### Proxy {#proxy}

Bật **Sử dụng Proxy** nếu mạng của bạn cần. Các ô sau hiện ra:

| Ô | Cần nhập |
|---|---|
| **Địa chỉ proxy** | Địa chỉ và cổng, ví dụ `proxy.local:8080` |
| **Tên đăng nhập**, **Mật khẩu** | Chỉ khi proxy yêu cầu. Nút hình con mắt hiện mật khẩu |
| **Domain** | Domain Windows, nếu công ty bạn dùng |

Proxy dùng cho cả tải ảnh lẫn cập nhật.

## Hiệu năng {#performance}

**Số worksheet đồng thời** là số worksheet được làm cùng lúc, mặc định là 5 và tối thiểu là 1. Số lớn hơn có thể nhanh hơn trên máy mạnh và tốn nhiều bộ nhớ hơn. Nếu máy chậm đi khi đang chạy, hãy giảm số này.

Nếu bạn giảm khi đang chạy, những worksheet phải nhường chỗ sẽ lưu slide của mình và chờ tới lượt.

## Xem trước {#preview}

**Font thay thế** dùng cho những font máy bạn không có, mặc định là Arial. Cài đặt này chỉ ảnh hưởng tới hình xem trước trong ứng dụng. Presentation vẫn giữ font của mẫu.

## Chẩn đoán {#diagnostics}

**Thư mục** cho biết SlideFiller lưu cài đặt, lượt chạy, ảnh xem trước và nhật ký ở đâu. Bấm vào đường dẫn để sao chép, hoặc **Mở thư mục** để tới đó.

**Nhật ký** là log của chính ứng dụng, và tự thêm dòng mới khi bạn đang xem. Bấm vào số cảnh báo hoặc số lỗi để lần lượt tới từng chỗ, và bấm **Sao chép log** để lấy nội dung. Bạn cần nhật ký này khi [báo lỗi](faq.md#bug-reports).

## Phím tắt {#keyboard-shortcuts}

| Phím | Việc |
|---|---|
| <kbd>Ctrl</kbd>+<kbd>1</kbd>, <kbd>2</kbd>, <kbd>3</kbd> | Mở Tạo mới, Tiến độ, Kết quả |
| <kbd>Ctrl</kbd>+<kbd>,</kbd> | Mở cài đặt |
| <kbd>Ctrl</kbd>+<kbd>Enter</kbd> | [Bắt đầu chạy](start.md#run-button) |
| <kbd>Alt</kbd>+<kbd>↑</kbd>, <kbd>↓</kbd> | Dời một dòng trong [Tiến độ](controls.md#order-and-priority) hoặc một [cách cắt](pictures.md#crops) |
| <kbd>Ctrl</kbd>+<kbd>A</kbd> | [Chọn tất cả](controls.md#several-at-once), khi đang ở chế độ chọn |
| <kbd>Shift</kbd>+bấm vào một con số | Tới cảnh báo hoặc vấn đề phía trước |
| <kbd>Esc</kbd> | Đóng hộp thoại, thoát chế độ chọn |

Các ô nhập cột có [phím tắt riêng](placeholders.md#columns-of-a-placeholder).
