---
title: Presentation sẽ tạo
---

## Tên, vị trí lưu và loại file {#name-folder-and-format}

Phần đầu của **Tạo mới** áp dụng cho cả lượt chạy.

**Tên lượt chạy** giúp phân biệt các lượt chạy trong Tiến độ và Kết quả, nên không được trùng. Muốn dùng lại một tên, hãy xóa lượt chạy cũ trước.

**Vị trí lưu** là nơi chứa các presentation. SlideFiller tạo một thư mục cho mỗi workbook, và trong đó một file cho mỗi worksheet:

```text
Vị trí lưu/
└── NhanSu/             workbook
    ├── Thiết kế.pptx   worksheet
    └── Hỗ trợ.pptx
```

**Loại file** là `.pptx` cho bài thuyết trình thường, hoặc `.ppsx` cho file mở ra là trình chiếu ngay.

Sau mỗi lượt chạy, vị trí lưu được để trống lại để bạn không lỡ ghi đè lên kết quả vừa rồi.

## Danh sách file và kết quả kiểm tra {#list-of-files-and-checks}

Bước 5, **Presentation sẽ tạo**, liệt kê mọi file của lượt chạy cùng số slide.

![Bước 5 với hai presentation](/img/vi/step-5.png)

SlideFiller kiểm tra file ngay khi bạn thiết lập và báo hai loại:

- **Vấn đề** phải sửa xong mới chạy được.
- **Cảnh báo** không ngăn bạn chạy, nhưng kết quả có thể không như ý.

Số lượng hiện ở cuối cửa sổ. Bấm vào đó để tới chỗ cần xem. [Lỗi và cảnh báo](errors.md) giải thích từng loại.

Nếu đã có file cùng tên, ứng dụng hỏi trước khi ghi đè. File cũ sẽ mất ngay khi những slide đầu tiên của file mới được lưu.

## Thời điểm bắt đầu {#start-of-the-run}

Bấm **Chạy** hoặc nhấn <kbd>Ctrl</kbd>+<kbd>Enter</kbd>. Các file được kiểm tra thêm một lần. Nếu có thay đổi khiến lượt chạy không làm được, ứng dụng không tạo gì cả và cho bạn biết lý do.

![Mọi thứ đã sẵn sàng](/img/vi/new-ready.png)

Những gì đã thiết lập trong **Tạo mới** vẫn còn khi bạn đóng ứng dụng, trừ mật khẩu. Chúng được xóa khi lượt chạy bắt đầu.
