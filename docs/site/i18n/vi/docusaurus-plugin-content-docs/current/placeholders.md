---
title: Placeholder và văn bản
sidebar_label: Placeholder
---

Ở bước 3, **Thay thế Văn bản**, bạn cho biết cột nào điền vào placeholder nào của slide.

![Bước 3 với cột của từng placeholder](/img/vi/step-3.png)

## Gắn cột vào placeholder {#give-a-placeholder-its-columns}

Bấm vào tên cột bên dưới ô để thêm, hoặc gõ tên cột. Thường thì một cột là đủ.

Nếu gắn nhiều cột, cột đầu tiên có nội dung sẽ được dùng. Ví dụ đặt *Biệt danh* trước *Họ tên*: ai có biệt danh thì hiện biệt danh, còn lại hiện họ tên. Kéo các cột để đổi thứ tự.

Có ba trường hợp:

| Trường hợp | Trên slide |
|---|---|
| Có cột chứa nội dung | Hiện nội dung đó |
| Mọi cột đã gắn đều trống ở hàng này | Để trống, và hàng này có một [cảnh báo](errors.md#texts-missing) |
| Chưa gắn cột nào | Giữ nguyên placeholder như bạn viết, để bạn nhận ra. Riêng khối mang tên này có thể biến mất |

## Nhiều hơn một giá trị {#more-than-a-value}

Placeholder theo cú pháp [Mustache](https://mustache.github.io/mustache.5.html). Phần lớn mẫu chỉ cần `{{Họ tên}}`. Các cách viết còn lại dành cho nội dung thay đổi theo dữ liệu.

| Viết | Kết quả |
|---|---|
| `{{Tên}}` | Giá trị |
| `{{#Thẻ}}…{{/Thẻ}}` | Đoạn ở giữa, lặp lại cho từng mục |
| `{{^Thẻ}}…{{/Thẻ}}` | Đoạn ở giữa, chỉ khi không có giá trị |
| `{{.}}` | Mục hiện tại, dùng bên trong một khối |
| `{{Địa chỉ.City}}` | Một trường của giá trị JSON |
| `{{!ghi chú}}` | Không hiện gì. Đây là ghi chú cho riêng bạn |

Hai tính năng khác của Mustache là partial và đổi dấu ngoặc không dùng được ở đây.

### Chỉ hiện chữ khi có giá trị {#show-text-only-when-there-is-a-value}

Với đoạn sau, ai không có số điện thoại sẽ hiện "Chưa có số":

```text
{{#SĐT}}Gọi {{.}}{{/SĐT}}{{^SĐT}}Chưa có số{{/SĐT}}
```

Hàng đó vẫn có cảnh báo vì ô trống. Bên trong khối, hãy viết `{{.}}` thay vì lặp lại tên: ở đó, ô có dấu phẩy được coi là một danh sách.

Bạn chỉ cần gắn cột vào `SĐT` một lần cho mọi chỗ dùng tên này.

### Lặp lại cho một danh sách {#repeat-text-for-a-list}

Viết các mục trong một ô, cách nhau bằng dấu phẩy: `Figma, Sketch, Blender`. Ô có dấu hai chấm thì không được tách. Khi đó đoạn này:

```text
{{#Công cụ}}• {{.}} {{/Công cụ}}
```

thành `• Figma • Sketch • Blender`.

### Dùng trường của giá trị JSON {#use-fields-of-a-json-value}

Nếu ô chứa `{"City": "Huế", "Country": "Việt Nam"}` và cột đó điền vào `Địa chỉ`, thì `{{Địa chỉ.City}}` cho ra `Huế`.

:::caution[Cẩn thận]

Dấu chấm dùng để đọc một trường, nên tên placeholder không được có dấu chấm. Với cột tên `S.T.T`, hãy viết placeholder như `{{STT}}` rồi gắn cột đó vào.

:::

## Khi chữ không được thay {#when-a-text-is-not-replaced}

Nếu một khối được mở mà không đóng, ví dụ có `{{#Thẻ}}` nhưng thiếu `{{/Thẻ}}`, cả hộp văn bản được giữ nguyên. Khi thấy placeholder còn trên slide đã tạo, hãy kiểm tra dấu ngoặc trước.
