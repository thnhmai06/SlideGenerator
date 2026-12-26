---
title: Dữ liệu
---

Bước 1, **Dữ liệu**, quyết định worksheet nào và hàng nào thành slide. Cách trình bày workbook nằm ở [Chuẩn bị Workbook](prepare-workbook.md).

![Bước 1 với hai worksheet và phần xem trước các hàng](/img/vi/step-1.png)

Khi đóng bước này, dòng của nó cho biết đã chọn bao nhiêu worksheet và lấy được bao nhiêu hàng.

## Dấu phân cách {#separator}

Chỉ có với file `.csv` và `.tsv`. Đây là ký tự ngăn giữa các cột: dấu phẩy, chấm phẩy, tab hoặc gạch đứng (`|`). **Tự động nhận** hầu như luôn đúng. Nếu phần xem trước dồn tất cả vào một cột, hãy tự chọn ký tự.

## Chọn worksheet {#worksheet-choice}

- **Ô đánh dấu** của một worksheet đưa nó vào lượt chạy. Mỗi worksheet được chọn tạo ra một presentation.
- **Chọn tất cả** chọn hoặc bỏ chọn toàn bộ. Khi đang tìm, nút này thành **Chọn tất cả kết quả tìm** và chỉ áp dụng cho những worksheet đang hiện.
- **Tìm worksheet** thu gọn danh sách. Những gì bạn đã chọn ngoài kết quả tìm vẫn giữ nguyên.

Dòng của mỗi worksheet cho biết số hàng, nội dung cần lấy và kết quả: số slide, **Bỏ qua**, hoặc **Bộ lọc chưa hợp lệ**.

## Nội dung cần lấy {#row-selection}

| Lựa chọn | Ô nhập | Lấy gì |
|---|---|---|
| **Tất cả** | | Mọi hàng |
| **Khoảng** | **Từ**, **Đến** | Từ hàng này đến hàng kia, ví dụ 11 đến 20 |
| **Chia phần** | **Phần số**, **Tổng số phần** | Một trong nhiều phần bằng nhau, ví dụ phần 2 trên 4 |

Hàng tên cột không được tính, nên hàng 1 là hàng dữ liệu đầu tiên. **Đến** có thể lớn hơn số hàng; khi đó lượt chạy dừng ở hàng cuối cùng.

*Chia phần* tiện khi muốn chia danh sách dài cho nhiều máy: mỗi máy lấy một phần của cùng workbook.

## Xem trước {#preview}

**Xem trước** mở một bảng bên dưới worksheet. Phía trên bảng ghi những hàng được dùng, ví dụ *Sử dụng nội dung từ 11 đến 20 (tổng: 54)*. Bảng hiện 20 hàng đầu tiên trong số đó, kèm số thứ tự. Những cột bạn dùng ở bước 3 hoặc 4 được đánh dấu.

## Thông báo về worksheet {#notices-about-a-worksheet}

| Thông báo | Cách xử lý |
|---|---|
| Dữ liệu sheet này không được sử dụng ở Bước 3 hoặc Bước 4 | Chưa cột nào của nó được gắn vào đâu. Gắn một cột, hoặc bỏ worksheet ra |
| Chỉ đọc được một cột | Chọn **Dấu phân cách** khác |
| Hàng đầu tiên có vẻ không phải hàng tên cột | Phần lớn cột không có tên. Bỏ tiêu đề phía trên hàng tên cột |
| Có nhiều cột cùng tên … | Chỉ cột đầu tiên được dùng. Đổi tên các cột kia nếu bạn cần chúng |
| Không có nội dung trong phạm vi này | Khoảng bắt đầu sau hàng cuối cùng nên không tạo file |
| Worksheet này không có nội dung | Không tạo file cho worksheet này |
