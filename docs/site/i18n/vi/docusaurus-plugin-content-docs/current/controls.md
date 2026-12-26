---
title: Điều khiển lượt chạy
---

Trong [Tiến độ](progress.md), bạn có thể tạm dừng, tiếp tục, dừng và đổi thứ tự ở mọi cấp: cả lượt chạy, một workbook hoặc một worksheet.

## Tạm dừng, tiếp tục và dừng {#pause-resume-and-stop}

| Nút | Điều xảy ra |
|---|---|
| **Tạm dừng** | Lưu các slide đã xong và đóng file. Tiếp tục lúc nào cũng được |
| **Tiếp tục** | Làm tiếp sau slide đã lưu cuối cùng. Dùng được cả với worksheet bị lỗi |
| **Dừng** | Lưu các slide đã xong rồi kết thúc hẳn. Ứng dụng hỏi trước, vì không tiếp tục được nữa |

Nút trên lượt chạy hoặc workbook áp dụng cho mọi phần bên trong còn làm tiếp được. Slide đang làm dở lúc bạn tạm dừng hoặc dừng sẽ bị bỏ; khi tiếp tục, slide đó được làm lại.

**Tạm dừng tất cả**, **Tiếp tục tất cả** và **Dừng tất cả** ở thanh phía trên áp dụng cho mọi lượt chạy. Lệnh dừng luôn tính cả những worksheet đang bị ẩn vì tìm hoặc lọc, và câu hỏi xác nhận cho biết có bao nhiêu.

## Thứ tự ưu tiên {#order-and-priority}

Danh sách này là hàng đợi: ở trên thì làm trước. Mặc định có năm worksheet được làm cùng lúc, và bạn đổi được số này trong [cài đặt](settings.md#performance).

| Muốn | Làm |
|---|---|
| Dời lượt chạy, workbook hoặc worksheet | Kéo tay nắm ⠿, hoặc bấm vào tên rồi nhấn <kbd>Alt</kbd>+<kbd>↑</kbd> hoặc <kbd>↓</kbd> |
| Đưa lượt chạy lên đầu | Rê chuột vào phần bên trái của dòng rồi bấm **Lên trên cùng** |
| Đưa lượt chạy xuống cuối | Rê chuột vào phần bên phải của dòng rồi bấm **Xuống dưới cùng** |

Workbook chỉ dời trong lượt chạy của nó, worksheet chỉ dời trong workbook của nó. Bạn làm được việc này cả khi đang chạy: worksheet phải nhường chỗ sẽ lưu các slide đã xong và làm tiếp khi tới lượt.

Phần đã kết thúc nằm ở cuối danh sách và không còn chỗ trong hàng đợi.

## Thao tác nhiều mục cùng lúc {#several-at-once}

Bấm **Chọn** ở thanh phía trên. Các ô đánh dấu hiện ra thay cho biểu tượng.

![Thanh phía trên khi đang chọn](/img/vi/progress-choose.png)

| Thành phần | Chức năng |
|---|---|
| Ô đánh dấu của một dòng | Chọn dòng đó cùng mọi thứ bên trong |
| **Chọn tất cả**, <kbd>Ctrl</kbd>+<kbd>A</kbd> | Chọn mọi dòng đang hiện, nên có thể tìm hoặc lọc trước để thu hẹp |
| **Tạm dừng (n)**, **Tiếp tục (n)**, **Dừng (n)** | Áp dụng cho các worksheet đã chọn. Con số là số worksheet thực hiện được thao tác đó |
| ×, <kbd>Esc</kbd> | Thoát chọn |

Bạn vẫn mở được các dòng, nhưng không đổi được thứ tự.

## Thay đổi file trong lúc tạm dừng {#file-changes-during-a-pause}

Khi lượt chạy đang tạm dừng, bạn mở và sửa file của nó được. Khi tiếp tục:

- Nội dung mới của workbook được dùng từ slide kế tiếp. Những slide đã tạo không đổi.
- Những gì bạn sửa trong presentation đang làm dở vẫn còn.
- Nếu bạn đã xóa presentation, nó được làm lại từ slide đầu.

:::caution[Đừng thêm hay xóa hàng phía trên chỗ đang làm]

SlideFiller làm tiếp theo vị trí: xong 9 slide thì lấy hàng 10. Nếu chèn một hàng ở phía trên, sẽ có hàng xuất hiện hai lần. Nếu xóa một hàng, sẽ có hàng bị sót. Hãy thêm hàng mới ở cuối.

:::

## Cửa sổ đã đóng và việc thoát ứng dụng {#closed-window-and-exit}

Đóng cửa sổ không kết thúc ứng dụng. Ứng dụng vẫn nằm ở khay hệ thống (trên macOS là Dock) và các lượt chạy vẫn tiếp tục. Menu ở khay có **Hiện cửa sổ** và **Thoát**.

Khi bạn đang làm việc ở cửa sổ khác, ứng dụng gửi thông báo lúc lượt chạy xong và lúc có worksheet đầu tiên bị lỗi.

Để kết thúc hẳn, chọn **Thoát** trong menu ở khay, hoặc nhấn <kbd>Cmd</kbd>+<kbd>Q</kbd> trên macOS. Các slide đã xong được lưu và lượt chạy được tạm dừng. Lần sau mở lại, bạn bấm tiếp tục.

Nếu hệ thống không có khay, hoặc bạn đã tắt **Đóng xuống khay** trong [cài đặt](settings.md#appearance), đóng cửa sổ là thoát ứng dụng.

## Sự cố sập ứng dụng và mất điện {#crashes-and-power-cuts}

Mở lại SlideFiller. Lượt chạy vẫn ở đó, đang tạm dừng, và làm tiếp khi bạn bấm tiếp tục. Những slide làm sau lần lưu cuối, nhiều nhất khoảng năm phút, được làm lại.
