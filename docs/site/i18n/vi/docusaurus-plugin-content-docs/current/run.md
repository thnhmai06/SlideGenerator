---
title: Thông tin lượt chạy
---

Phần trên của **Tạo mới** chứa những gì áp dụng cho cả lượt chạy: tên, nơi lưu file, loại file và các workbook được dùng.

![Thông tin lượt chạy](/img/vi/run-info.png)

## Tên lượt chạy {#run-name}

Tên giúp phân biệt các lượt chạy trong **Tiến độ** và **Kết quả**, và cũng là tên của log. Tên dài tối đa 100 ký tự.

Khi bạn chưa gõ gì, lượt chạy lấy tên file của workbook đầu tiên, thêm (2), (3)… phía sau nếu tên đó đã có. Xóa trống ô để quay về cách đặt tên này.

Tên không được trùng. Muốn dùng lại một tên, hãy xóa lượt chạy cũ khỏi [Kết quả](results.md#deletion) trước.

## Vị trí lưu {#save-folder}

Gõ đường dẫn đầy đủ như `D:\Slides`, hoặc bấm **Chọn…**. Thư mục chưa có sẽ được tạo. Trong đó, SlideFiller tạo một thư mục cho mỗi workbook, và trong thư mục này một file cho mỗi worksheet:

```text
Vị trí lưu/
└── NhanSu/             workbook
    ├── Thiết kế.pptx   worksheet
    └── Hỗ trợ.pptx
```

Khi đường dẫn không dùng được, lý do hiện ngay dưới ô:

| Thông báo | Nguyên nhân |
|---|---|
| Cần đường dẫn đầy đủ | Đường dẫn thiếu phần đầu, ví dụ `Slides\Thang5` |
| Đường dẫn không được chứa `< > " \| ? *` | Đường dẫn có một trong các ký tự này, hoặc có dấu hai chấm không nằm sau tên ổ đĩa |
| Tên … không được kết thúc bằng dấu cách hay dấu chấm | Windows bỏ các ký tự này nên thư mục sẽ mang tên khác |
| Windows không cho đặt tên … | Các tên như `CON`, `NUL` dành riêng cho Windows |
| … dài quá 255 ký tự | Tên của một thư mục hoặc file quá dài |
| Không ghi được vào thư mục này | Bạn không có quyền ghi, hoặc ổ đĩa chưa được kết nối |

Sau mỗi lượt chạy, ô này được để trống lại để bạn không lỡ ghi đè lên kết quả vừa rồi.

## Loại file {#file-format}

- `.pptx` là bài thuyết trình thường.
- `.ppsx` mở ra là trình chiếu ngay. Muốn sửa thì mở nó từ trong PowerPoint.

Lựa chọn này áp dụng cho mọi file của lượt chạy.

## Đường dẫn ảnh trên máy {#picture-paths-on-this-computer}

**Cho phép đường dẫn ảnh trên máy** cho phép ô chỉ tới ảnh bằng đường dẫn như `D:\Anh\ha.jpg`. Khi tắt, chỉ link được dùng.

Mục này tắt sẵn để workbook của người khác không thể âm thầm đưa file của bạn lên slide.

## Danh sách workbook {#list-of-workbooks}

Bên dưới thông tin lượt chạy là các workbook được dùng, kèm số lượng.

**Thêm workbook.** Kéo file vào cửa sổ, hoặc bấm **Thêm workbook**. Bạn thêm được nhiều file cùng lúc. File không đúng loại và workbook đã có trong danh sách sẽ bị bỏ qua, và một thông báo cho biết đó là file nào. Workbook mới dùng sẵn mẫu và các thiết lập thay thế của workbook ngay trên nó.

**Tìm workbook** thu gọn danh sách ngay khi bạn gõ. Không cần gõ dấu hay gõ đủ chữ.

**File vừa được sửa.** Khi bạn sửa workbook hoặc mẫu ở chương trình khác rồi quay lại, ứng dụng tự đọc lại file và báo cho bạn trong vài giây. Các thiết lập vẫn còn.

### Dòng tiêu đề của workbook {#heading-of-a-workbook}

Bấm vào dòng tiêu đề để mở hoặc đóng một workbook. Mỗi lúc chỉ mở một workbook.

| Thành phần | Chức năng |
|---|---|
| Tên file | Khi hai file trùng tên, thư mục cũng được hiện ra |
| Tóm tắt | Số presentation và số slide, hoặc điều đang chờ: **Đang đọc file…**, **Cần mật khẩu**, **Không tìm thấy file**, **Không đọc được file** |
| Cảnh báo và vấn đề | Số lượng trong workbook này |
| **Chép sang…** | [Chép thiết lập](#same-setup-for-other-workbooks) sang workbook khác. Cần có ít nhất hai workbook |
| **Bỏ workbook** | Bỏ khỏi lượt chạy. File trên máy vẫn còn. Nếu bạn đã thiết lập gì đó, ứng dụng hỏi lại trước |

### File của workbook {#file-of-a-workbook}

Workbook đang mở bắt đầu bằng **Đường dẫn file workbook**. Bạn có thể gõ đường dẫn khác; <kbd>Enter</kbd> để áp dụng, <kbd>Esc</kbd> để lấy lại đường dẫn cũ.

- **Mở file** mở workbook bằng Excel, hoặc chương trình mở loại file đó trên máy bạn.
- **Mở thư mục** cho thấy file nằm ở đâu.
- **Thay đổi** chọn file khác. Mẫu, bộ lọc và thiết lập thay thế của workbook sẽ mất, nên ứng dụng hỏi lại trước.
- **Thử lại** hiện ra khi không đọc được file, ví dụ vì chương trình khác đang khóa nó.

Bên dưới là năm bước, mỗi lúc mở một bước. Khi bước đang đóng, dòng của nó tóm tắt những gì bạn đã chọn. Các trang tiếp theo nói về từng bước.

### Workbook có mật khẩu {#workbook-with-a-password}

Ô nhập mật khẩu hiện ra thay cho các bước. Nút hình con mắt cho thấy những gì bạn gõ. Bấm **Mở khóa** để đọc file.

Nếu đóng ứng dụng trước khi chạy, bạn phải nhập lại mật khẩu.

Khi lượt chạy đã bắt đầu, mật khẩu được lưu cùng nó trong thư mục dữ liệu của ứng dụng, ở dạng đọc được. Ứng dụng cần mật khẩu để tiếp tục lượt chạy sau khi khởi động lại. Khi không cần nữa, hãy xóa lượt chạy khỏi **Kết quả**.

### Thiết lập chung cho nhiều workbook {#same-setup-for-other-workbooks}

Thiết lập xong một workbook, rồi bấm **Chép sang…** trên nó. Cửa sổ hiện ra liệt kê các workbook khác và cho biết điều sẽ xảy ra với từng workbook:

| Trạng thái | Ý nghĩa |
|---|---|
| cùng mẫu | Mọi thiết lập thay thế cũ được thay bằng thiết lập mới |
| thay … | Workbook đó đổi sang mẫu này, rồi nhận các thiết lập thay thế |
| chưa có mẫu | Nhận cả mẫu lẫn thiết lập thay thế |
| đang đọc file, không đọc được file, cần mật khẩu | Lúc này chưa chọn được |

Tìm theo tên, đánh dấu những workbook cần chép hoặc **Chọn tất cả**, rồi bấm **Chép thiết lập**. Nếu có thiết lập cũ sắp bị ghi đè, ứng dụng hỏi thêm một lần.

Những cột workbook kia không có sẽ bị bỏ. Ảnh nào không còn cột nào thì phải thiết lập lại. Phần chọn worksheet và hàng không được chép.

## Xóa tất cả {#clear-all}

**Xóa tất cả** ở góc trên bên phải làm trống cả trang. Đánh dấu **Chỉ xóa các workbook** để giữ lại tên, vị trí lưu và loại file. Thao tác này không hoàn tác được. File trên máy không bị ảnh hưởng.
