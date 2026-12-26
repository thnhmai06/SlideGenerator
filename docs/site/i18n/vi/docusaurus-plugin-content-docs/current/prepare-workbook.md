---
title: Chuẩn bị Workbook
---

Workbook chứa dữ liệu. Mỗi worksheet trong đó thành một presentation, và mỗi hàng thành một slide.

## Loại file hỗ trợ {#supported-files}

| File | Ghi chú |
|---|---|
| `.xlsx`, `.xls`, `.xlsb`, `.xltx` | Workbook và mẫu của Excel |
| `.csv`, `.tsv` | File văn bản, được coi là workbook có một worksheet |

File có macro (`.xlsm`) phải lưu lại thành `.xlsx` trước. SlideFiller không bao giờ sửa workbook của bạn.

## Bố cục worksheet {#worksheet-layout}

Hàng đầu tiên có nội dung là hàng tên cột. Mỗi hàng bên dưới thành một slide.

| Họ tên | Chức vụ | Thành phố | Ảnh |
|---|---|---|---|
| Nguyễn Thu Hà | Thiết kế sản phẩm | Hà Nội | `https://example.com/ha.jpg` |
| Trần Minh Đức | Họa sĩ minh họa | Huế | `https://example.com/duc.jpg` |

- **Không đặt tiêu đề phía trên hàng tên cột.** Tiêu đề như "Danh sách nhân sự 2026" sẽ bị coi là tên cột.
- **Mỗi cột một tên khác nhau.** Nếu hai cột trùng tên, chỉ cột đầu tiên được dùng. Chữ hoa và chữ thường được coi là như nhau.
- **Cột nào cần dùng thì phải có tên.** Cột không tên không dùng được.
- **Mỗi presentation một worksheet.** Những hàng thuộc các file khác nhau thì đặt ở các worksheet khác nhau. Tên worksheet thành tên file.

## Ô văn bản {#text-cells}

Ô được đọc đúng như Excel hiển thị, kể cả định dạng ngày và số. Muốn slide hiện `1.250.000 ₫`, hãy định dạng ô như vậy trong Excel.

| Ô chứa | Trên slide |
|---|---|
| Chữ, số hoặc ngày | Đúng những gì Excel hiện trong ô |
| Trống | Không có gì, trừ khi bạn gắn thêm cột thứ hai để dự phòng |
| Lỗi như `#N/A` | Được coi là trống |
| `Figma, Sketch, Blender` | Giữ nguyên đoạn chữ, hoặc thành [danh sách](prepare-template.md#lists) nếu mẫu yêu cầu |
| `{"City": "Huế"}` | Giữ nguyên đoạn chữ, hoặc [một trường của nó](prepare-template.md#json-fields) |

:::note[Lưu ý]

SlideFiller không tính công thức mà lấy kết quả đã lưu trong file. Một số chương trình lưu công thức không kèm kết quả, và những ô đó sẽ bị đọc là trống. Chỉ cần mở file bằng Excel rồi lưu lại một lần.

:::

## Ô hình ảnh {#picture-cells}

Ghi vào ô nơi có ảnh. Ảnh chèn thẳng vào ô trong Excel không đọc được.

| Ô chứa | Ví dụ | Điều kiện |
|---|---|---|
| Link tới ảnh | `https://example.com/ha.jpg` | Link phải mở ra chính tấm ảnh, không phải trang web có ảnh đó. Có thể bỏ `https://` |
| Link Google Drive tới một file | `https://drive.google.com/file/d/…` | Đã chia sẻ để ai có link cũng xem được |
| Link Google Drive tới một thư mục | `https://drive.google.com/drive/folders/…` | Chia sẻ như trên. File đầu tiên trong thư mục được dùng |
| Đường dẫn trên máy | `D:\Anh\ha.jpg` | Đường dẫn đầy đủ, và đã bật [**Cho phép đường dẫn ảnh trên máy**](run.md#picture-paths-on-this-computer) |

Đường dẫn như `anh\ha.jpg` là chưa đầy đủ nên không dùng được.

## Mật khẩu {#passwords}

Workbook có mật khẩu vẫn dùng được. SlideFiller [hỏi mật khẩu](run.md#workbook-with-a-password) khi bạn thêm file.
