---
title: Kết quả
---

Lượt chạy chuyển sang thẻ **Kết quả** khi đã xong, đã dừng hoặc bị lỗi. Dấu chấm trên thẻ cho biết có kết quả bạn chưa mở.

![Một lượt chạy đã xong](/img/vi/results.png)

Phần lớn trang này dùng giống Tiến độ:

- [Các cấp](progress.md#levels) lượt chạy, workbook, worksheet và hàng
- [Tìm và lọc](progress.md#search-and-filter), ở đây với các trạng thái **Xong**, **Đã dừng** và **Lỗi**
- [Dòng của lượt chạy](progress.md#line-of-a-run-workbook-or-worksheet), với giờ kết thúc thay cho giờ bắt đầu
- [Mở file](progress.md#files) và [các hàng](progress.md#rows-of-a-worksheet)
- [Thao tác nhiều mục cùng lúc](controls.md#several-at-once)

Ở đây không có tạm dừng, không có dừng và không có thứ tự để đổi. Phần còn lại của trang nói về những gì chỉ Kết quả mới có.

## Nhóm theo thời gian {#groups-by-age}

Lượt chạy được xếp nhóm theo giờ kết thúc: **Hôm nay**, **Hôm qua**, **Đầu tuần này**, **Tuần trước**… cho tới **Cũ hơn**. Tuần bắt đầu từ thứ Hai. Khi bạn tìm, các nhóm biến mất và kết quả khớp nhất đứng đầu.

## Cảnh báo {#warnings}

Một lượt chạy có thể xong mà vẫn có cảnh báo, ví dụ có ảnh không tải được. Bấm vào số cảnh báo để tới đúng những hàng đó. [Lỗi và cảnh báo](errors.md) giải thích từng loại.

## Worksheet bị lỗi {#failed-worksheets}

Nếu một worksheet bị lỗi, các worksheet khác không bị ảnh hưởng.

1. Bấm vào trạng thái **Lỗi**. Worksheet mở ra và cho thấy lý do cùng cách xử lý.
2. Sửa nguyên nhân.
3. Bấm **Tiếp tục** trên worksheet, workbook hoặc lượt chạy. **Tiếp tục tất cả** ở thanh phía trên áp dụng cho mọi worksheet bị lỗi trong danh sách.

Lượt chạy quay về **Tiến độ**, và ứng dụng chuyển sang đó cùng nó. Các slide đã tạo vẫn được giữ. Worksheet đã xong hoặc đã dừng không bị động tới.

## Sửa lại vài hàng {#corrections-to-a-few-rows}

Không thể chạy lại một kết quả. Để sửa vài slide, hãy sửa thẳng trong PowerPoint, hoặc tạo lượt chạy mới chỉ lấy những hàng đó bằng [**Khoảng**](workbooks.md#row-selection) ở bước 1. Nhớ chọn vị trí lưu khác, nếu không file đầu tiên sẽ bị ghi đè.

## Xóa khỏi Kết quả {#deletion}

Nút thùng rác trên một dòng xóa lượt chạy, workbook hoặc worksheet đó khỏi Kết quả. **Xóa tất cả** làm trống danh sách, còn **Xóa (n)** xóa những gì bạn đã chọn.

Ứng dụng hỏi trước, và câu hỏi cho biết điều sẽ xảy ra:

- Lịch sử và log bị xóa.
- Các presentation vẫn còn trong thư mục, kể cả những file còn thiếu slide.
- Worksheet bị lỗi không tiếp tục được nữa.
- Lượt chạy không còn worksheet nào cũng bị xóa, và tên của nó dùng lại được.
- Worksheet đang bị ẩn vì tìm hoặc lọc cũng bị xóa khi bạn xóa cả lượt chạy hoặc xóa tất cả. Câu hỏi cho biết có bao nhiêu.
