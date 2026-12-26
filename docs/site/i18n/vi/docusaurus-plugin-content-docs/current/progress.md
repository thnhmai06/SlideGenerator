---
title: Tiến độ
---

Thẻ **Tiến độ** hiện các lượt chạy chưa kết thúc. Mở lượt chạy để thấy workbook, mở workbook để thấy worksheet, mở worksheet để thấy từng hàng và log.

![Một lượt chạy đang diễn ra](/img/vi/progress.png)

## Thứ tự ưu tiên {#order-and-priority}

Danh sách này là hàng đợi: ở trên thì làm trước. Bạn có thể kéo lượt chạy, workbook hoặc worksheet sang chỗ khác, hoặc đưa lượt chạy lên trên cùng hay xuống dưới cùng, kể cả khi đang chạy. Worksheet phải nhường chỗ sẽ lưu các slide đã xong và làm tiếp khi tới lượt.

Mặc định có năm worksheet được làm cùng lúc. Bạn đổi được số này trong [cài đặt](settings.md#performance).

## Các nút điều khiển {#run-controls}

| Thao tác | Điều xảy ra |
|---|---|
| **Tạm dừng** | Lưu các slide đã xong và đóng file. Tiếp tục lúc nào cũng được |
| **Tiếp tục** | Làm tiếp sau slide đã lưu cuối cùng. Dùng được cả với worksheet bị lỗi |
| **Dừng** | Lưu các slide đã xong rồi kết thúc worksheet. Không tiếp tục được nữa |

Lượt chạy, workbook và worksheet đều có các nút này. Muốn thao tác nhiều mục cùng lúc, bấm **Chọn**.

## Thay đổi file trong lúc tạm dừng {#file-changes-during-a-pause}

Khi lượt chạy đang tạm dừng, bạn mở và sửa file của nó được. Khi tiếp tục:

- Nội dung mới của workbook được dùng từ slide kế tiếp. Những slide đã tạo không đổi.
- Những gì bạn sửa trong presentation đang làm dở vẫn còn.
- Nếu bạn đã xóa presentation, nó được làm lại từ slide đầu.

:::caution[Đừng thêm hay xóa hàng phía trên chỗ đang làm]

SlideFiller làm tiếp theo vị trí: xong 9 slide thì lấy hàng 10. Nếu chèn một hàng ở phía trên, sẽ có hàng xuất hiện hai lần. Nếu xóa một hàng, sẽ có hàng bị sót. Hãy thêm hàng mới ở cuối.

:::

## Cửa sổ đã đóng và việc thoát ứng dụng {#closed-window-and-exit}

Đóng cửa sổ không kết thúc ứng dụng. Ứng dụng vẫn nằm ở khay hệ thống (trên macOS là Dock) và các lượt chạy vẫn tiếp tục. Khi bạn đang làm việc ở cửa sổ khác, ứng dụng gửi thông báo lúc lượt chạy xong và lúc có worksheet đầu tiên bị lỗi.

Để kết thúc hẳn, chọn **Thoát** trong menu ở khay, hoặc nhấn Cmd+Q trên macOS. Các slide đã xong được lưu và lượt chạy được tạm dừng. Lần sau mở lại, bạn bấm tiếp tục.

Nếu hệ thống không có khay, hoặc bạn đã tắt **Đóng xuống khay** trong cài đặt, đóng cửa sổ là thoát ứng dụng.

## Sự cố sập ứng dụng và mất điện {#crashes-and-power-cuts}

Mở lại SlideFiller. Lượt chạy vẫn ở đó, đang tạm dừng, và làm tiếp khi bạn bấm tiếp tục. Những slide làm sau lần lưu cuối, nhiều nhất khoảng năm phút, được làm lại.
