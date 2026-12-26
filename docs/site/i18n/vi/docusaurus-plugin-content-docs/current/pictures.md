---
title: Hình ảnh
---

Ở bước 4, **Thay thế Hình ảnh**, bạn thay ảnh trên mẫu bằng ảnh mà workbook chỉ tới.

![Bước 4 với cột Ảnh đã chọn](/img/vi/step-4.png)

Bấm vào một ảnh trên slide, rồi chọn cột chứa ảnh. Giống như văn bản, bạn gắn được nhiều cột, và cột đầu tiên có ảnh dùng được sẽ được chọn.

## Ô có thể chứa gì {#what-the-cell-may-hold}

- **Link tới ảnh.** `https://example.com/ha.jpg`. Có thể bỏ `https://`.
- **Link Google Drive.** Chia sẻ file để ai có link cũng xem được. Nếu là link thư mục, file đầu tiên trong đó được dùng.

- **Đường dẫn trên máy.** `D:\Anh\ha.jpg`. Phải là đường dẫn đầy đủ, và bạn phải bật **Cho phép đường dẫn ảnh trên máy** ở đầu trang. Mục này tắt sẵn để workbook của người khác không thể âm thầm đưa file của bạn lên slide.

Ảnh chèn thẳng vào ô trong Excel không đọc được. Hãy dùng link hoặc đường dẫn.

## Ảnh thay thế {#replacement-picture}

Chọn **Ảnh thay thế** cho những hàng không có ảnh dùng được, ví dụ hình bóng người màu xám. Nếu không chọn, các hàng đó giữ ảnh trên mẫu. Trường hợp nào thì hàng đó cũng có một [cảnh báo](errors.md#picture-missing).

## Cách cắt {#crops}

Ảnh hiếm khi đúng tỉ lệ với khung trên slide nên phải cắt bớt. **Cách cắt** quyết định giữ lại phần nào. SlideFiller thử từ trên xuống và dùng cách đầu tiên được.

Danh sách mặc định hợp cả với ảnh chân dung lẫn ảnh khác:

1. Đặt điểm giữa hai mắt vào một phần ba phía trên.
2. Nếu không thấy mắt, đặt khuôn mặt hơi cao hơn chính giữa.
3. Nếu không có khuôn mặt, giữ phần nhiều chi tiết nhất. Cách này luôn dùng được.

Bạn có thể sửa, đổi thứ tự, bỏ bớt, hoặc thêm một trong hai kiểu cắt.

### Điểm neo {#anchor-point}

Kiểu này bám vào một điểm và đặt điểm đó vào chỗ cố định trong khung.

- **Neo theo** chọn điểm: khuôn mặt (cả khuôn mặt hoặc một bộ phận như mũi, mắt) hoặc chính tấm ảnh.
- **Anchor** dời điểm khỏi chỗ đó. 0 và 0 là không dời.
- **Pivot** là vị trí của điểm trong khung, từ 0 (trái hoặc trên) đến 1 (phải hoặc dưới). 0,5 và 0,5 là chính giữa.

Cách cắt theo khuôn mặt bị bỏ qua khi không tìm thấy khuôn mặt.

### Vùng {#region}

Kiểu này tìm phần đáng giữ lại.

| Loại | Giữ lại |
|---|---|
| **Attention** | Phần dễ thu hút ánh nhìn |
| **Entropy** | Phần nhiều chi tiết nhất |
| **Low** | Phía trái hoặc phía trên |
| **High** | Phía phải hoặc phía dưới |
| **All** | Tất cả. Ảnh bị kéo giãn cho đầy khung nên có thể méo |

## Chất lượng ảnh {#quality}

Ảnh chỉ bị cắt, không bị thu nhỏ, và được lưu không mất chất lượng. Vì vậy presentation có nhiều ảnh lớn có thể rất nặng. Thông tin máy ảnh, thời gian và địa điểm trong ảnh không được chép theo.

Bạn có thể giới hạn cỡ ảnh và tốc độ tải trong [cài đặt](settings.md#network).

## Khi mất mạng {#when-the-network-is-lost}

SlideFiller chờ và tự làm tiếp khi có mạng lại. Ứng dụng chỉ bỏ qua một ảnh khi mạng vẫn chạy mà link của ảnh thì không.
