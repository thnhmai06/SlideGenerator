---
title: Workbook
---

Bước 1, **Dữ liệu**, quyết định những hàng nào thành slide.

![Bước 1 với hai worksheet và phần xem trước các hàng](/img/vi/step-1.png)

## File dùng được {#files-you-can-use}

SlideFiller đọc `.xlsx`, `.xls`, `.xlsb`, `.xltx`, `.csv` và `.tsv`, và không bao giờ sửa workbook của bạn. Ứng dụng không nhận file có macro (`.xlsm`); hãy lưu lại thành `.xlsx`.

Một lượt chạy dùng được nhiều workbook, nhưng mỗi workbook chỉ thêm được một lần.

## Cách trình bày worksheet {#how-a-worksheet-should-look}

Hàng đầu tiên có nội dung là hàng tên cột. Mỗi hàng bên dưới thành một slide.

| Họ tên | Chức vụ | Thành phố |
|---|---|---|
| Nguyễn Thu Hà | Thiết kế sản phẩm | Hà Nội |
| Trần Minh Đức | Họa sĩ minh họa | Huế |

Đừng đặt tiêu đề bảng phía trên hàng tên cột, vì khi đó tiêu đề sẽ bị coi là tên cột. Nếu hai cột trùng tên, chỉ cột đầu tiên được dùng.

Ô được đọc đúng như Excel hiển thị, kể cả định dạng ngày và số. Muốn slide hiện `1.250.000 ₫`, hãy định dạng ô như vậy trong Excel. Khi điền chữ, ô có lỗi như `#N/A` được coi là trống.

:::note[Lưu ý]

SlideFiller không tính công thức mà lấy kết quả đã lưu trong file. Một số chương trình lưu công thức không kèm kết quả, và những ô đó sẽ bị đọc là trống. Chỉ cần mở file bằng Excel rồi lưu lại một lần.

:::

## Chọn hàng {#choose-the-rows}

Bỏ dấu chọn ở worksheet bạn không cần. Với các worksheet còn lại, **Nội dung cần lấy** có ba lựa chọn:

| Lựa chọn | Lấy gì |
|---|---|
| **Tất cả** | Mọi hàng |
| **Khoảng** | Từ hàng này đến hàng kia, ví dụ 11 đến 20 |
| **Chia phần** | Một trong nhiều phần bằng nhau, ví dụ phần 2 trên 4 |

Hàng tên cột không được tính, nên hàng 1 là hàng dữ liệu đầu tiên. **Xem trước** hiện những hàng đầu tiên sẽ được lấy.

*Chia phần* tiện khi muốn chia danh sách dài cho nhiều máy: mỗi máy lấy một phần của cùng workbook.

## Workbook có mật khẩu {#workbooks-with-a-password}

SlideFiller hỏi mật khẩu khi bạn thêm file. Nếu đóng ứng dụng trước khi chạy, bạn phải nhập lại.

Khi lượt chạy đã bắt đầu, mật khẩu được lưu cùng nó trong thư mục dữ liệu của ứng dụng, ở dạng đọc được. Ứng dụng cần mật khẩu để tiếp tục lượt chạy sau khi khởi động lại. Khi không cần nữa, hãy xóa lượt chạy khỏi **Kết quả**.

## File CSV {#csv-files}

Ứng dụng tự nhận ra dấu ngăn giữa các cột: dấu phẩy, chấm phẩy, tab hoặc `|`. Nếu phần xem trước dồn tất cả vào một cột, hãy tự chọn **Dấu phân cách**.

## Chép thiết lập sang workbook khác {#copy-a-setup-to-another-workbook}

Khi nhiều workbook dùng chung một mẫu, hãy thiết lập một workbook, bấm **Chép sang…** trên nó rồi chọn các workbook khác. Mẫu và quy tắc thay văn bản, hình ảnh được chép sang, trừ những cột workbook kia không có. Ảnh nào không còn cột nào thì phải thiết lập lại. Phần chọn hàng không được chép.
