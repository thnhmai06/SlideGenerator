---
title: Thay thế Văn bản
---

Ở bước 3, **Thay thế Văn bản**, bạn cho biết cột nào điền vào placeholder nào của slide.

![Bước 3 với cột của từng placeholder](/img/vi/step-3.png)

Bước này cần có mẫu. Khi đóng, dòng của nó cho biết bao nhiêu placeholder đã có cột.

## Ghi chú {#notes}

**Thay cả trong ghi chú** hiện ra khi ghi chú của slide có placeholder. Khi bật, các placeholder đó cũng được điền. Khi tắt, ghi chú được chép nguyên văn. Placeholder chỉ có trong ghi chú nằm ở mục **Trong ghi chú**.

## Danh sách placeholder {#list-of-placeholders}

Mỗi dòng có tên placeholder ở bên trái và ô chứa các cột của nó ở bên phải. Placeholder dùng ở nhiều chỗ chỉ có một dòng. **Tìm placeholder** thu gọn danh sách, và danh sách dài thì cuộn được.

## Cột của placeholder {#columns-of-a-placeholder}

Có hai cách thêm cột:

- Bấm vào tên cột bên dưới ô, ví dụ **+ Họ tên**.
- Gõ vào ô. Ứng dụng gợi ý những cột khớp; nhấn <kbd>Enter</kbd> để thêm.

Thường thì một cột là đủ. Nếu gắn nhiều cột, cột đầu tiên có nội dung sẽ được dùng, và các con số trong ô cho biết thứ tự. Ví dụ đặt *Biệt danh* trước *Họ tên*: ai có biệt danh thì hiện biệt danh, còn lại hiện họ tên.

| Thao tác trong ô | Chuột | Phím |
|---|---|---|
| Đổi thứ tự | Kéo cột | <kbd>Alt</kbd>+<kbd>←</kbd>, <kbd>→</kbd> |
| Bỏ một cột | Rê chuột vào cột rồi bấm × | <kbd>Delete</kbd> |
| Sửa tên cột | Bấm vào cột | <kbd>Enter</kbd> |
| Chọn nhiều cột | Kéo từ chỗ trống | <kbd>Shift</kbd>+<kbd>←</kbd>, <kbd>→</kbd> |
| Chọn tất cả | | <kbd>Ctrl</kbd>+<kbd>A</kbd> |

**Mẹo nhập** phía trên danh sách liệt kê đầy đủ.

## Nội dung trên slide {#text-on-the-slide}

| Trường hợp | Trên slide |
|---|---|
| Có cột chứa nội dung | Hiện nội dung đó |
| Mọi cột đã gắn đều trống ở hàng này | Để trống, và hàng này có một [cảnh báo](errors.md#texts-missing) |
| Chưa gắn cột nào | Giữ nguyên placeholder như bạn viết, để bạn nhận ra. Riêng khối mang tên này có thể biến mất |

Điều kiện, danh sách và trường của giá trị JSON được viết ngay trong mẫu. Xem [Cú pháp placeholder](prepare-template.md#placeholder-syntax).

## Thông báo về placeholder {#notices-about-a-placeholder}

| Thông báo | Cách xử lý |
|---|---|
| Chưa gắn cột vào placeholder | Thêm một cột, hoặc cứ để vậy nếu muốn giữ dấu ngoặc trên slide |
| Không worksheet nào đã chọn có cột đã gắn | Kiểm tra tên cột, hoặc chọn đúng worksheet ở bước 1. Nếu không, chữ sẽ để trống |
| Slide mẫu không còn placeholder này | Placeholder đã bị đổi tên hoặc xóa trong PowerPoint. Chọn cái mới ở **Chuyển sang placeholder khác…**, hoặc bấm **Bỏ quy tắc** |
