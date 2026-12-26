---
title: Chuẩn bị Mẫu
---

Mẫu là một file PowerPoint bình thường. Với mỗi hàng dữ liệu, SlideFiller chép một slide của file này rồi điền dữ liệu vào.

## Loại file hỗ trợ {#supported-files}

`.pptx` và `.potx`. Ứng dụng không nhận file có macro và file có mật khẩu.

## Slide mẫu {#template-slide}

1. Thiết kế slide trong PowerPoint đúng như bạn muốn, với nội dung ví dụ.
2. Thay mỗi đoạn chữ sẽ thay đổi bằng một placeholder: một cái tên trong ba cặp ngoặc nhọn, ví dụ `{{{Họ tên}}}`.
3. Chèn một ảnh vào mỗi chỗ cần ảnh từ workbook.
4. Đặt tên cho các ảnh đó.
5. Lưu file.

![Slide mẫu với bốn placeholder và một ảnh tròn](/img/vi/template.png)

File có thể có nhiều slide. Bạn chọn slide cần chép trong ứng dụng, các slide khác bị bỏ qua.

## Placeholder văn bản {#text-placeholders}

Định dạng placeholder như chữ thường. Dữ liệu điền vào sẽ giữ font, cỡ và màu chữ đó.

Nên đặt tên placeholder giống tên cột cho dễ nhớ, nhưng không bắt buộc. Bạn gắn chúng với nhau ở [bước 3](placeholders.md).

Bạn có thể đặt placeholder trong:

- hộp văn bản và shape
- ô của bảng
- SmartArt
- tiêu đề, nhãn và hộp chữ của biểu đồ
- ghi chú của slide, khi bật **Thay cả trong ghi chú** ở bước 3

Tên chuỗi dữ liệu và tên danh mục trong biểu đồ lấy từ dữ liệu của biểu đồ nên không được điền.

## Hình ảnh {#pictures}

Ảnh nào cũng được, vì chỉ vị trí, kích thước và đường viền là quan trọng. Muốn ảnh tròn, dùng **Picture Format > Crop > Crop to Shape** trong PowerPoint. Shape được tô bằng ảnh cũng dùng được.

SlideFiller liệt kê ảnh theo tên trong PowerPoint, ban đầu là những tên như *Picture 7*. Đổi tên trong **Home > Arrange > Selection Pane** để dễ phân biệt. Các ảnh cùng tên trên một slide sẽ nhận cùng một ảnh.

## Cú pháp placeholder {#placeholder-syntax}

Placeholder theo cú pháp [Mustache](https://mustache.github.io/mustache.5.html). Phần lớn mẫu chỉ cần `{{{Họ tên}}}`. Các cách viết còn lại dành cho nội dung thay đổi theo dữ liệu.

| Viết | Kết quả |
|---|---|
| `{{{Tên}}}` | Giá trị |
| `{{#Thẻ}}…{{/Thẻ}}` | Đoạn ở giữa, lặp lại cho từng mục |
| `{{^Thẻ}}…{{/Thẻ}}` | Đoạn ở giữa, chỉ khi không có giá trị |
| `{{{.}}}` | Mục hiện tại, dùng bên trong một khối |
| `{{{Địa chỉ.City}}}` | Một trường của giá trị JSON |
| `{{!ghi chú}}` | Không hiện gì. Đây là ghi chú cho riêng bạn |

Giá trị có ba dấu ngoặc ở mỗi bên, còn chỗ mở và đóng khối chỉ có hai. Nếu viết ba, đoạn chữ trong khối sẽ không được lặp lại hay ẩn đi.

Hai tính năng khác của Mustache là partial và đổi dấu ngoặc không dùng được ở đây.

### Văn bản có điều kiện {#conditional-text}

Với đoạn sau, ai không có số điện thoại sẽ hiện "Chưa có số":

```text
{{#SĐT}}Gọi {{{.}}}{{/SĐT}}{{^SĐT}}Chưa có số{{/SĐT}}
```

Hàng đó vẫn có cảnh báo vì ô trống. Bên trong khối, hãy viết `{{{.}}}` thay vì lặp lại tên: ở đó, ô có dấu phẩy được coi là một danh sách.

Bạn chỉ cần gắn cột vào `SĐT` một lần cho mọi chỗ dùng tên này.

### Danh sách {#lists}

Viết các mục trong một ô, cách nhau bằng dấu phẩy: `Figma, Sketch, Blender`. Ô có dấu hai chấm thì không được tách. Khi đó đoạn này:

```text
{{#Công cụ}}• {{{.}}} {{/Công cụ}}
```

thành `• Figma • Sketch • Blender`.

### Trường của giá trị JSON {#json-fields}

Nếu ô chứa `{"City": "Huế", "Country": "Việt Nam"}` và cột đó điền vào `Địa chỉ`, thì `{{{Địa chỉ.City}}}` cho ra `Huế`.

:::caution[Cẩn thận]

Dấu chấm dùng để đọc một trường, nên tên placeholder không được có dấu chấm. Với cột tên `S.T.T`, hãy viết placeholder như `{{{STT}}}` rồi gắn cột đó vào.

:::

### Văn bản không được thay {#unreplaced-text}

Nếu một khối được mở mà không đóng, ví dụ có `{{#Thẻ}}` nhưng thiếu `{{/Thẻ}}`, cả hộp văn bản được giữ nguyên. Khi thấy placeholder còn trên slide đã tạo, hãy kiểm tra dấu ngoặc trước.

## Nội dung của slide tạo ra {#content-of-the-made-slides}

Mỗi slide là một bản chép đầy đủ: bố cục, hiệu ứng, biểu đồ, SmartArt và ghi chú đều còn, và bạn sửa tiếp được trong PowerPoint. Hai thứ bị bỏ:

- nhận xét (comment)
- liên kết tới slide khác trong file mẫu, vì chúng sẽ không dẫn tới đâu. Bạn sẽ thấy một [cảnh báo](errors.md#slide-links-removed) về việc này. Liên kết tới trang web vẫn còn.
