---
title: Lượt chạy đầu tiên
---

Trong bài này, bạn tạo thẻ nhân sự cho bảy người thuộc hai nhóm. Kết quả là hai presentation, mỗi nhóm một file.

## 1. File mẫu {#1-sample-files}

Tải hai file sau về cùng một thư mục:

- [`NhanSu.xlsx`](pathname:///SlideFiller/samples/NhanSu.xlsx) là workbook. File có hai worksheet *Thiết kế* và *Hỗ trợ*, với các cột Họ tên, Chức vụ, Thành phố, Email và Ảnh.
- [`TheNhanSu.pptx`](pathname:///SlideFiller/samples/TheNhanSu.pptx) là mẫu. Slide trong file có các placeholder `{{{Họ tên}}}`, `{{{Chức vụ}}}`, `{{{Thành phố}}}`, `{{{Email}}}` và một ảnh tròn tên *Ảnh*.

Mở ra xem hai file khớp với nhau thế nào, rồi đóng lại. Ảnh chân dung là link tới trang này nên máy cần có mạng.

## 2. Workbook {#2-workbook}

Mở SlideFiller. Bạn đang ở thẻ **Tạo mới**.

![Thẻ Tạo mới khi chưa thêm gì](/img/vi/new-empty.png)

Bấm **Thêm workbook** và chọn `NhanSu.xlsx`, hoặc kéo file vào cửa sổ. SlideFiller lấy tên workbook làm tên lượt chạy; bạn có thể gõ tên khác.

Ở **Vị trí lưu**, bấm **Chọn…** và chọn nơi lưu các presentation.

Workbook giờ hiện năm bước. Bước 1, **Dữ liệu**, đã chọn sẵn cả hai worksheet nên bạn không cần làm gì ở đó.

## 3. Mẫu {#3-template}

Ở bước 2, **Mẫu**, bấm **Chọn mẫu** và chọn `TheNhanSu.pptx`. Hình xem trước của slide hiện ra.

![Bước 2 với slide mẫu](/img/vi/step-2.png)

## 4. Cột cho văn bản và hình ảnh {#4-columns-for-text-and-pictures}

Mở bước 3, **Thay thế Văn bản**. Mỗi placeholder của slide có một ô. Bấm vào cột cần điền vào đó: **+ Họ tên** dưới *Họ tên*, **+ Chức vụ** dưới *Chức vụ*, và tương tự với các ô còn lại.

![Bước 3 với cột của từng placeholder](/img/vi/step-3.png)

Mở bước 4, **Thay thế Hình ảnh**. Bấm vào ảnh tròn trên slide, rồi bấm **+ Ảnh** ở **Cột chứa ảnh**. Giữ nguyên phần cách cắt.

![Bước 4 với cột Ảnh đã chọn](/img/vi/step-4.png)

## 5. Bước kiểm tra cuối và lượt chạy {#5-final-check-and-run}

Bước 5, **Presentation sẽ tạo**, liệt kê những file bạn sắp có: `Thiết kế.pptx` với 4 slide và `Hỗ trợ.pptx` với 3 slide.

![Bước 5 với hai presentation](/img/vi/step-5.png)

Bấm **Chạy**. Ứng dụng chuyển sang **Tiến độ** để bạn theo dõi các slide đang được tạo.

![Một lượt chạy đang diễn ra](/img/vi/progress.png)

Khi xong, lượt chạy chuyển sang **Kết quả**. Mở thư mục từ đó, bạn sẽ thấy:

```text
NhanSu/
├── Thiết kế.pptx
└── Hỗ trợ.pptx
```

## Bước tiếp theo {#next-steps}

Thử với file của bạn. [Chuẩn bị Workbook](prepare-workbook.md) nói rõ dữ liệu cần trình bày thế nào, còn [Chuẩn bị Mẫu](prepare-template.md) chỉ cách biến một slide có sẵn thành mẫu.
