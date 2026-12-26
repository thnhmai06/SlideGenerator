---
title: Tiến độ
---

Thẻ **Tiến độ** hiện các lượt chạy chưa kết thúc và mọi thứ bên trong chúng. Con số trên thẻ cho biết có bao nhiêu lượt.

![Một lượt chạy đang diễn ra](/img/vi/progress.png)

## Các cấp {#levels}

Có bốn cấp. Bấm vào một dòng để mở nó và thấy cấp tiếp theo. Trong mỗi danh sách, mỗi lúc chỉ mở một dòng.

| Cấp | Biểu tượng | Bên trong |
|---|---|---|
| Lượt chạy | Hai chấm nối nhau | Log và các workbook |
| Workbook | Tờ giấy | Log và các worksheet |
| Worksheet | Lưới ô | Log và các hàng. Mỗi worksheet tạo một presentation |
| Hàng | Slide | Log của hàng đó. Mỗi hàng tạo một slide |

## Thanh phía trên {#upper-bar}

Thanh này luôn hiện khi bạn cuộn trang.

| Thành phần | Chức năng |
|---|---|
| Tổng số bên trái | Có bao nhiêu lượt chạy, và bao nhiêu lượt đang diễn ra |
| **Tạm dừng tất cả**, **Tiếp tục tất cả**, **Dừng tất cả** | Áp dụng cho mọi lượt chạy trong danh sách. **Tiếp tục tất cả** hiện thay cho **Tạm dừng tất cả** khi không còn gì để tạm dừng. Xem [Điều khiển lượt chạy](controls.md) |
| Ô tìm | [Tìm](#search-and-filter) lượt chạy, workbook và worksheet |
| **Chọn** | [Chọn nhiều dòng](controls.md#several-at-once) để thao tác một lần |
| Hình phễu | [Lọc](#search-and-filter) theo trạng thái |

## Tìm và lọc {#search-and-filter}

**Ô tìm** tìm trong tên lượt chạy, workbook, worksheet và presentation. Không cần gõ dấu hay gõ đủ chữ: `nhansu` tìm ra *Nhân sự*. Nếu tên lượt chạy khớp, bạn thấy toàn bộ lượt chạy đó. Nếu không, bạn chỉ thấy những worksheet khớp. Lượt chạy có tên khớp đứng trước.

**Hình phễu** chỉ giữ lại worksheet có trạng thái bạn đánh dấu: **Đang chạy**, **Đang chờ**, **Tạm dừng** hoặc **Lỗi**. Ô ở đầu danh sách chọn hoặc bỏ tất cả.

Thanh phía trên cho biết tìm thấy bao nhiêu lượt chạy. Lượt chạy chỉ khớp một phần sẽ ghi có bao nhiêu worksheet khớp và bao nhiêu đang bị ẩn. Bấm **Hiện tất cả** trong đó để thấy cả phần bị ẩn. Nếu không có gì khớp, bấm **Xóa tìm kiếm và bộ lọc** để bắt đầu lại.

Khi đang tìm hoặc lọc, bạn không đổi thứ tự được.

## Dòng của lượt chạy, workbook, worksheet {#line-of-a-run-workbook-or-worksheet}

Từ trái sang phải:

| Thành phần | Ý nghĩa |
|---|---|
| Tay nắm ⠿ | Kéo để [đổi thứ tự](controls.md#order-and-priority) |
| Tên | Dấu chấm sau tên lượt chạy cho biết lượt đó mới và bạn chưa mở |
| Thời gian, chỉ có ở lượt chạy | Giờ bắt đầu chạy. Rê chuột vào tên để xem giờ tạo và vị trí lưu |
| Nút thư mục và nút file | Xem [Mở file](#files) |
| Số cảnh báo | Bấm để mở dòng log tiếp theo có cảnh báo. <kbd>Shift</kbd>+bấm để đi ngược lại |
| Trạng thái | Xem [Trạng thái](#status) |
| Số slide | Số đã tạo trên tổng số, ví dụ 04/07. Dấu `?` nghĩa là chưa đếm xong số hàng |
| Thanh tiến độ | Đã làm được tới đâu, theo màu của trạng thái |
| Các nút bên phải | [Tạm dừng hoặc tiếp tục, và dừng](controls.md#pause-resume-and-stop) |

## Trạng thái {#status}

| Trạng thái | Ý nghĩa |
|---|---|
| **Đang chờ** | Chưa tới lượt. Sẽ tự bắt đầu |
| **Đang chạy** | Đang tạo slide |
| **Tạm dừng** | Chờ bạn bấm **Tiếp tục** |
| **Xong** | Đã tạo đủ slide |
| **Lỗi** | Kết thúc vì có lỗi. Bấm vào trạng thái để tới chỗ bị lỗi |
| **Đã dừng** | Bạn đã cho kết thúc |

Trong lúc nút bạn bấm đang có tác dụng, bạn thấy **Đang tạm dừng…** hoặc **Đang dừng…**.

Lượt chạy và workbook mang trạng thái của những gì bên trong. Nếu có phần đang chạy thì là đang chạy; sau đó lần lượt xét đang chờ, tạm dừng, lỗi và đã dừng. Chỉ khi mọi thứ bên trong đều xong thì mới là xong. Dấu đỏ cạnh trạng thái cho biết có phần bên trong bị lỗi trong khi phần còn lại vẫn tiếp tục.

## Mở file {#files}

| Nút | Có ở đâu | Mở gì |
|---|---|---|
| **Mở thư mục** | Lượt chạy, workbook và worksheet đã kết thúc | Thư mục chứa presentation của chúng |
| **Mở presentation** | Worksheet đã kết thúc hoặc đang tạm dừng, và có ít nhất một slide | File trong PowerPoint |

Nếu thư mục không còn, ứng dụng mở thư mục gần nhất còn lại và báo cho bạn.

## Các hàng của worksheet {#rows-of-a-worksheet}

Mở một worksheet để thấy các hàng của nó. Khi worksheet đang chạy, hàng mới nhất luôn hiện ra. Danh sách hiện mười hàng, nhiều hơn thì cuộn.

![Các hàng của một worksheet, trong đó một hàng đang mở](/img/vi/rows.png)

| Thành phần | Ý nghĩa |
|---|---|
| Số bên trái | Số thứ tự của slide trong presentation |
| **Hàng** … | Số thứ tự của hàng trong worksheet, không tính hàng tên cột. Số này khác số slide khi bạn chỉ lấy một khoảng hàng |
| Cảnh báo | Số cảnh báo của hàng này |
| Tình trạng | Xem bên dưới |

Bấm vào một hàng để xem log của nó: từng đoạn chữ, từng ảnh lấy từ cột nào.

Tình trạng của hàng đang làm cho biết việc đang diễn ra: **Đang tải ảnh**, **Đang chờ mạng**, **Đang cắt ảnh**, **Đang lưu**, hoặc chỉ là **Đang xử lý**. Hàng đã làm là **Xong**, hoặc **Lỗi** nếu worksheet bị lỗi ở hàng đó.

**Đến hàng** hiện ra khi có hơn mười hàng. Gõ số và danh sách tự cuộn theo; nhấn <kbd>Enter</kbd> để tới ngay. Ứng dụng cho biết khi hàng đó chưa được tạo hoặc không tồn tại.

## Worksheet bị lỗi {#failed-worksheet}

Mở worksheet bị lỗi để thấy lý do và cách xử lý trong khung màu đỏ. Các worksheet khác vẫn tiếp tục. Sửa nguyên nhân rồi bấm **Tiếp tục** để làm tiếp sau slide đã lưu cuối cùng. Nếu cả lượt chạy đã kết thúc, bạn tìm nó ở [Kết quả](results.md#failed-worksheets).

## Khi lượt chạy kết thúc {#end-of-a-run}

Khi mọi thứ trong lượt chạy đã xong, đã dừng hoặc bị lỗi, lượt chạy chuyển sang **Kết quả**. Nếu lúc đó bạn đang mở nó, nó ở lại Tiến độ cho tới khi bạn đóng, để không có gì biến mất khi bạn đang xem.

Khi không có lượt chạy nào, nút **Tạo mới** đưa bạn về thẻ Tạo mới.
