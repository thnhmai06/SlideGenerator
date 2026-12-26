---
title: Log
---

Log cho biết điều gì đã xảy ra và vào lúc nào. Đây là nơi cần xem khi một slide không như ý. Lượt chạy, workbook, worksheet và hàng đều có log riêng, ở cả **Tiến độ** lẫn **Kết quả**.

## Các cấp của log {#levels-of-the-log}

| Log của | Chứa gì |
|---|---|
| Lượt chạy | Lúc bắt đầu, tạm dừng, kết thúc |
| Workbook | File có mở được hay không |
| Worksheet | Đọc được bao nhiêu hàng, presentation được lưu lúc nào, vì sao bị lỗi |
| Hàng | Từng đoạn chữ, từng ảnh lấy từ cột nào |

## Khung log {#log-box}

| Thành phần | Chức năng |
|---|---|
| **Nhấn để mở rộng** | Ban đầu khung chỉ hiện ba dòng cuối. Bấm để đọc hết |
| **Thu gọn** | Thu khung lại |
| Số cảnh báo, số lỗi | Tới dòng tiếp theo thuộc loại đó. <kbd>Shift</kbd>+bấm để đi ngược lại |
| **Sao chép log** | Sao chép mọi dòng. Nút này có khi khung đang mở rộng |
| **Tiếp tục lúc** … | Vạch ngang trong log. Phần phía trên xảy ra trước khi lượt chạy được tiếp tục |

Khi đang chạy, dòng mới tự hiện thêm.

## Các dòng về một hàng {#lines-about-a-row}

| Dòng | Ý nghĩa |
|---|---|
| Đã điền 4 placeholder: Họ tên ← Họ tên, … | Mỗi đoạn chữ lấy từ cột nào |
| … (Biệt danh trống) | Một cột bị bỏ qua, và lý do |
| Đã đặt ảnh vào "Ảnh", lấy từ cột "Ảnh" | Ảnh lấy từ đâu |
| … không thấy khuôn mặt nên dùng cách cắt tiếp theo | Các cách cắt đầu không được và cách khác đã được dùng |
| Không có chữ cho 1 placeholder, để trống | Mọi cột đều trống ở hàng này |
| Không có ảnh cho "Ảnh", … | Không cột nào có ảnh dùng được, và ứng dụng đã dùng gì thay |
| Đã tạo slide 5 | Slide đã xong |

Số hàng không tính hàng tên cột. Nếu tên cột nằm ở hàng đầu, hàng 1 ở đây là hàng 2 trong Excel.

## Cách chia sẻ log {#log-sharing}

Bấm **Sao chép log**. Log không chứa nội dung ô, trừ những gì nằm trong cột ảnh, thường là link và đường dẫn. Log có đường dẫn file, tên worksheet và tên cột, nên hãy đọc lại trước khi đăng ở đâu đó.

Ứng dụng có log riêng ở **Cài đặt > [Chẩn đoán](settings.md#diagnostics)**.
