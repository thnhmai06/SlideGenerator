---
title: Chuẩn bị mẫu
sidebar_label: Mẫu
---

Mẫu là một file PowerPoint bình thường, `.pptx` hoặc `.potx`. Với mỗi hàng dữ liệu, SlideFiller chép một slide của file này. Ứng dụng không nhận file có macro và file có mật khẩu.

## Làm slide mẫu {#make-the-slide}

1. Thiết kế slide trong PowerPoint đúng như bạn muốn, với nội dung ví dụ.
2. Thay mỗi đoạn chữ sẽ thay đổi bằng một placeholder: tên của dữ liệu trong hai cặp ngoặc nhọn, ví dụ `{{Họ tên}}`. Định dạng nó như chữ thường; dữ liệu điền vào sẽ giữ font, cỡ và màu chữ đó.
3. Chèn một ảnh vào mỗi chỗ cần ảnh từ workbook. Ảnh nào cũng được, vì chỉ vị trí, kích thước và hình dạng là quan trọng. Muốn ảnh tròn, dùng **Picture Format > Crop > Crop to Shape** trong PowerPoint.
4. Lưu file.

Nên đặt tên placeholder giống tên cột cho dễ nhớ, nhưng không bắt buộc. Bạn sẽ gắn chúng với nhau trong ứng dụng.

:::tip[Đặt tên cho ảnh]

SlideFiller liệt kê ảnh theo tên trong PowerPoint, ban đầu là những tên như *Picture 7*. Đổi tên trong **Home > Arrange > Selection Pane** để dễ phân biệt. Các ảnh cùng tên trên một slide sẽ nhận cùng một ảnh.

:::

## Đặt placeholder ở đâu {#where-placeholders-work}

Bạn có thể đặt trong hộp văn bản, shape, ô của bảng, SmartArt, và tiêu đề, nhãn, hộp chữ của biểu đồ.

Ghi chú của slide cũng dùng được khi bạn bật **Thay cả trong ghi chú** ở bước 3. Nếu không, ghi chú được chép nguyên văn.

Tên chuỗi dữ liệu và tên danh mục trong biểu đồ lấy từ dữ liệu của biểu đồ nên không được điền.

## Chọn slide {#choose-the-slide}

Ở bước 2 của ứng dụng, chọn file mẫu rồi chọn slide cần chép. Chỉ slide này được dùng; các slide khác trong file bị bỏ qua.

![Bước 2 với slide mẫu](/img/vi/step-2.png)

Nếu bạn sửa mẫu khi ứng dụng đang mở, ứng dụng tự đọc lại file.

## Slide tạo ra giữ lại những gì {#what-the-made-slides-keep}

Mỗi slide là một bản chép đầy đủ: bố cục, hiệu ứng, biểu đồ, SmartArt và ghi chú đều còn, và bạn sửa tiếp được trong PowerPoint. Hai thứ bị bỏ:

- nhận xét (comment)
- liên kết tới slide khác trong file mẫu, vì chúng sẽ không dẫn tới đâu. Bạn sẽ thấy một [cảnh báo](errors.md#slide-links-removed) về việc này.
