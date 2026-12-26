---
title: Thay thế Hình ảnh
---

Ở bước 4, **Thay thế Hình ảnh**, bạn thay ảnh trên mẫu bằng ảnh mà workbook chỉ tới. Những gì ô có thể chứa nằm ở [Ô hình ảnh](prepare-workbook.md#picture-cells).

![Bước 4 với cột Ảnh đã chọn](/img/vi/step-4.png)

Bước này cần có mẫu. Khi đóng, dòng của nó cho biết bao nhiêu ảnh đã được thiết lập.

## Ảnh trên slide {#picture-on-the-slide}

Bấm vào một ảnh trên slide, hoặc vào tên của nó trong danh sách **Shape hình ảnh** bên cạnh. Bấm lần nữa để bỏ chọn. Khi các ảnh chồng lên nhau, bấm tiếp để chọn ảnh nằm dưới.

Ảnh đã thiết lập có dấu riêng. Ảnh có cảnh báo có dấu `!` trước tên. Ảnh bạn không thiết lập thì giữ nguyên như trên mẫu.

## Nguồn ảnh {#picture-source}

| Thành phần | Chức năng |
|---|---|
| **Cột chứa ảnh** | Các cột có link hoặc đường dẫn. Cột đầu tiên có ảnh dùng được sẽ được chọn. Ô này dùng giống [ô của văn bản](placeholders.md#columns-of-a-placeholder) |
| **Ảnh thay thế** | Ảnh trên máy cho những hàng không có ảnh dùng được, ví dụ hình bóng người màu xám. Gõ đường dẫn hoặc bấm **Chọn ảnh** |
| **Bỏ ảnh** | Bỏ ảnh thay thế |
| **Xóa tất cả** | Xóa các cột và ảnh thay thế của shape này |

Nếu không có ảnh thay thế, các hàng đó giữ ảnh trên mẫu và không cắt. Trường hợp nào thì hàng đó cũng có một [cảnh báo](errors.md#picture-missing).

## Cách cắt {#crops}

Ảnh hiếm khi đúng tỉ lệ với khung trên slide nên phải cắt bớt. **Cách cắt** quyết định giữ lại phần nào. Phần này hiện ra khi ảnh đã có cột hoặc ảnh thay thế. SlideFiller thử từ trên xuống và dùng cách đầu tiên được.

Danh sách mặc định hợp cả với ảnh chân dung lẫn ảnh khác:

1. **Điểm neo · Khuôn mặt · Giữa hai mắt** đặt điểm giữa hai mắt vào một phần ba phía trên.
2. **Điểm neo · Khuôn mặt · Cả khuôn mặt** đặt khuôn mặt hơi cao hơn chính giữa, nếu không thấy mắt.
3. **Vùng · Entropy** giữ phần nhiều chi tiết nhất, nếu không có khuôn mặt. Cách này luôn dùng được.

| Thành phần | Chức năng |
|---|---|
| Dòng của một cách cắt | Bấm để mở hoặc đóng phần thiết lập |
| Tay nắm ⠿ | Kéo để đổi thứ tự, hoặc nhấn <kbd>Alt</kbd>+<kbd>↑</kbd>, <kbd>↓</kbd> |
| × | Bỏ cách cắt. Không bỏ được cách cuối cùng còn lại |
| **+ Thêm cách cắt** | Thêm một **Điểm neo** hoặc một **Vùng** vào cuối |
| **Đặt lại** | Lấy lại danh sách mặc định |

### Điểm neo {#anchor-point}

Kiểu này bám vào một điểm và đặt điểm đó vào chỗ cố định trong khung.

![Phần thiết lập của một điểm neo](/img/vi/crop.png)

| Thiết lập | Ý nghĩa |
|---|---|
| **Kiểu cắt** | Đổi qua lại giữa **Điểm neo** và **Vùng** |
| **Neo theo** | **Khuôn mặt**, hoặc **Tỉ lệ ảnh** để lấy một điểm của chính tấm ảnh |
| **Bộ phận** | Với khuôn mặt: cả khuôn mặt, một mắt, giữa hai mắt, mũi, miệng hoặc một khóe miệng. Trái và phải tính theo người trong ảnh. Bạn cũng có thể bấm vào các chấm trên khuôn mặt vẽ sẵn |
| **Anchor** x, y | Dời điểm khỏi chỗ đó. 0 và 0 là không dời. 0,5 là một nửa cỡ khuôn mặt hoặc cỡ ảnh; với mắt là một nửa khoảng cách giữa hai mắt, với miệng là một nửa bề rộng miệng |
| **Pivot** x, y | Vị trí của điểm trong khung, từ 0 (trái hoặc trên) đến 1 (phải hoặc dưới). 0,5 và 0,5 là chính giữa |
| Mũi tên cạnh x và y | Đưa các số về ban đầu |

Khung bên phải có tỉ lệ của shape trên mẫu. Kéo điểm màu xanh trong đó để đặt pivot, hoặc dời nó bằng các phím mũi tên. Điểm tự bám vào các đường một phần ba và chính giữa. Các số phần trăm cho biết khung được chia thế nào. Với **Tỉ lệ ảnh**, có thêm một khung để đặt anchor theo cách tương tự.

Lăn chuột trên một ô số để tăng giảm từng bước 0,05.

Cách cắt theo khuôn mặt bị bỏ qua khi không tìm thấy khuôn mặt.

### Vùng {#region}

Kiểu này tìm phần đáng giữ lại. Ảnh ví dụ cho thấy mỗi **Loại vùng** cho ra gì với tỉ lệ của shape. **Chi tiết** mở đoạn code chọn phần giữ lại, trong thư viện ảnh libvips, giống link cùng tên trong ứng dụng.

Tọa độ thấp là phía trái hoặc phía trên của ảnh, tọa độ cao là phía phải hoặc phía dưới.

| Loại | Mô tả | Chi tiết |
|---|---|---|
| **Attention** | Tìm những đặc điểm dễ thu hút sự chú ý của con người. | [Chi tiết](https://github.com/libvips/libvips/blob/v8.18.8/libvips/conversion/smartcrop.c#L202-L318) |
| **Entropy** | Dùng phép đo entropy. | [Chi tiết](https://github.com/libvips/libvips/blob/v8.18.8/libvips/conversion/smartcrop.c#L104-L174) |
| **Low** | Đặt khung cắt về phía tọa độ thấp. | [Chi tiết](https://github.com/libvips/libvips/blob/v8.18.8/libvips/conversion/smartcrop.c#L358-L362) |
| **High** | Đặt khung cắt về phía tọa độ cao. | [Chi tiết](https://github.com/libvips/libvips/blob/v8.18.8/libvips/conversion/smartcrop.c#L381-L384) |
| **All** | Mọi phần đều đáng chú ý. Ảnh không bị cắt mà được kéo giãn cho đầy khung. | [Chi tiết](https://github.com/libvips/libvips/blob/v8.18.8/libvips/conversion/smartcrop.c#L386-L391) |

## Thông báo về hình ảnh {#notices-about-a-picture}

| Thông báo | Cách xử lý |
|---|---|
| Không worksheet nào đã chọn có cột đã gắn | Kiểm tra tên cột, hoặc chọn đúng worksheet ở bước 1 |
| Không tìm thấy ảnh thay thế của … | File đã bị di chuyển hoặc xóa. Hãy chọn lại |
| Slide mẫu không còn shape … | Shape đã bị đổi tên hoặc xóa trong PowerPoint. Chọn shape mới ở **Chuyển sang shape khác…**, hoặc bấm **Bỏ quy tắc** |

## Chất lượng ảnh {#quality}

Ảnh chỉ bị cắt, không bị thu nhỏ, và được lưu không mất chất lượng. Vì vậy presentation có nhiều ảnh lớn có thể rất nặng. Thông tin máy ảnh, thời gian và địa điểm trong ảnh không được chép theo.

Bạn có thể giới hạn cỡ ảnh và tốc độ tải trong [cài đặt](settings.md#network).

## Sự cố mất mạng {#network-loss}

SlideFiller chờ và tự làm tiếp khi có mạng lại. Ứng dụng chỉ bỏ qua một ảnh khi mạng vẫn chạy mà link của ảnh thì không.
