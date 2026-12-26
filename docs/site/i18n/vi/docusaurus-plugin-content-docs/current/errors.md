---
title: Lỗi và cảnh báo
---

Trang này giải thích mọi thông báo của ứng dụng về file và lượt chạy, cùng cách xử lý. Tên file và worksheet ở đây chỉ là ví dụ; khi tra cứu, hãy tìm trên trang này theo phần còn lại của câu.

**Vấn đề** ngăn lượt chạy bắt đầu. **Lỗi** làm một worksheet dừng giữa chừng. Các worksheet khác vẫn chạy, và các slide đã tạo được giữ. Sửa xong nguyên nhân, bấm **Tiếp tục** ở worksheet đó. **Cảnh báo** không ngăn gì cả, nhưng một số slide có thể thiếu nội dung.

## Workbook

### Không tìm thấy NhanSu.xlsx {#workbook-notfound}

Workbook đã bị di chuyển, đổi tên hoặc xóa, hoặc nằm trên ổ chưa kết nối. Đưa file về chỗ cũ. Nếu còn đang thiết lập, bạn cũng có thể bỏ nó ra rồi thêm lại từ chỗ mới.

### NhanSu.xlsx đang được mở ở chương trình khác {#workbook-locked}

Thường là Excel đang mở file. Đóng file ở đó. Nếu bạn không thấy file mở ở đâu, có thể chương trình đồng bộ hoặc sao lưu đang dùng nó; hãy chờ một chút.

### Không đọc được NhanSu.xlsx {#workbook-corrupt}

File bị hỏng, hoặc phần mở rộng không đúng với nội dung. Mở bằng Excel và lưu lại thành `.xlsx`.

### NhanSu.xlsx cần mật khẩu {#workbook-passwordrequired}

Trong **Tạo mới**, nhập mật khẩu khi ứng dụng hỏi. Nếu đang chạy, nghĩa là file được đặt mật khẩu sau khi bạn thiết lập: gỡ mật khẩu rồi tiếp tục.

### Mật khẩu của NhanSu.xlsx không còn đúng {#workbook-wrongpassword}

Mật khẩu bị đổi sau khi lượt chạy bắt đầu. Đặt lại mật khẩu cũ rồi tiếp tục, hoặc tạo lượt chạy mới.

### NhanSu.xlsx không có hàng nào để dùng {#workbook-norows}

Không worksheet nào có dữ liệu, hoặc lựa chọn ở bước 1 không còn hàng nào. Kiểm tra dấu chọn và **Nội dung cần lấy**. Hàng tên cột không được tính.

## Worksheet

### Không tìm thấy worksheet "Thiết kế" trong NhanSu.xlsx {#worksheet-notfound}

Worksheet đã bị đổi tên hoặc xóa sau khi bạn thiết lập. Đặt lại tên cũ cho nó.

### Phần hàng chọn ở "Thiết kế" không hợp lệ {#worksheet-invalidrowfilter}

Trong **Nội dung cần lấy**, hàng đầu phải từ 1 trở lên và không lớn hơn hàng cuối. Với **Chia phần**, số thứ tự của phần không được lớn hơn tổng số phần.

### "Thiết kế" không có hàng nào để dùng {#worksheet-norows}

Cảnh báo. Worksheet trống, hoặc khoảng đã chọn nằm ngoài dữ liệu. Ứng dụng không tạo file cho nó, các worksheet khác không bị ảnh hưởng.

### Không có cột "Họ tên" trong worksheet {#worksheet-columnnotfound}

Cảnh báo. Bước 3 hoặc bước 4 dùng một cột mà worksheet này không có, và các cột khác bạn gắn cho cùng chỗ đó cũng không có. Chữ sẽ để trống, còn ảnh là ảnh thay thế hoặc ảnh trên mẫu. Sửa tên cột trong workbook hoặc chọn cột khác.

### Có hai cột "Họ tên", dùng cột đầu tiên {#worksheet-duplicatecolumn}

Cảnh báo. Nếu bạn muốn dùng cột thứ hai, hãy đổi tên một trong hai cột.

## Mẫu {#template}

### Không tìm thấy file mẫu TheNhanSu.pptx {#template-notfound}

File mẫu đã bị di chuyển, đổi tên hoặc xóa. Đưa file về chỗ cũ. Lượt chạy cần file này cho tới slide cuối cùng.

### File mẫu TheNhanSu.pptx đang được mở ở chương trình khác {#template-locked}

Đóng file trong PowerPoint.

### Không đọc được file mẫu TheNhanSu.pptx {#template-corrupt}

File bị hỏng hoặc không phải bài thuyết trình. Mở bằng PowerPoint và lưu lại.

### File mẫu TheNhanSu.pptx có mật khẩu {#template-passwordprotected}

SlideFiller không mở được bài thuyết trình có mật khẩu. Gỡ mật khẩu trong PowerPoint ở **File > Info > Protect Presentation**.

### File mẫu TheNhanSu.pptx không còn slide 3 {#template-invalidslide}

Slide bạn chọn đã bị xóa. Khôi phục slide đó, hoặc chọn slide khác ở bước 2.

### Không có gì trên slide mẫu được thay {#template-nothingtoreplace}

Mọi slide sẽ giống hệt nhau. Gắn ít nhất một cột ở bước 3 hoặc bước 4. Nếu đã gắn, có thể tên không còn khớp với slide: hãy xem cảnh báo ở hai bước đó.

### Slide mẫu không có shape ảnh "Ảnh" {#template-shapenotfound}

Cảnh báo. Ảnh đã bị đổi tên hoặc xóa trong file mẫu. Chọn lại ảnh ở bước 4.

### Slide mẫu không có placeholder "Họ tên" {#template-placeholdernotfound}

Cảnh báo. Placeholder đã bị đổi tên hoặc xóa trong file mẫu. Nội dung của cột sẽ không hiện ở đâu.

### File mẫu TheNhanSu.pptx đã bị sửa {#template-changed}

Presentation đang làm dở được bắt đầu với phiên bản khác của mẫu, và slide mới không còn khớp vào đó. Khôi phục file mẫu cũ rồi tiếp tục, hoặc dừng lượt chạy này và tạo lượt mới.

## Presentation

### Thiết kế.pptx đang được mở ở chương trình khác {#presentation-locked}

File đang được tạo, hoặc file cũ sắp bị thay, đang mở trong PowerPoint. Đóng file lại.

### Không ghi được vào thư mục kết quả {#presentation-foldernotwritable}

Thư mục nằm trên ổ chưa kết nối, hoặc bạn không có quyền ghi. Kết nối lại ổ, hoặc chọn một thư mục trong thư mục người dùng của bạn.

### Thiết kế.pptx cũng là file mẫu của lượt chạy này {#presentation-overwritesinput}

Lượt chạy sẽ ghi đè lên chính file đầu vào của nó. Chọn vị trí lưu khác.

### Lượt chạy khác đang tạo Thiết kế.pptx {#presentation-usedbyanotherrun}

Một lượt chạy chưa kết thúc, có thể đang tạm dừng hoặc bị lỗi, cũng ghi vào file này. Chờ nó xong, dừng nó, hoặc chọn vị trí lưu khác.

### Ghi đè Thiết kế.pptx {#presentation-willoverwrite}

Cảnh báo. Đã có file cùng tên ở vị trí lưu. File đó sẽ mất ngay khi những slide đầu tiên được lưu. Muốn giữ, hãy chọn thư mục khác.

### Đường dẫn quá dài {#path-too-long}

Cảnh báo trên Windows. Đường dẫn dài hơn 259 ký tự nên PowerPoint có thể không mở được file. Chọn vị trí lưu có đường dẫn ngắn hơn.

## Hình ảnh {#pictures}

Slide vẫn được tạo, với cột dùng được tiếp theo, ảnh thay thế, hoặc ảnh trên mẫu. Nếu một cột khác có ảnh dùng được, đây chỉ là ghi chú trong log. Nếu không, đây là cảnh báo.

### … không tải được {#picture-linkunreachable}

Con số phía sau, nếu có, là mã phản hồi của trang web. 404 nghĩa là ảnh không có ở đó. 401 và 403 nghĩa là phải đăng nhập hoặc không được phép xem. Thử mở link trong cửa sổ ẩn danh của trình duyệt: nếu bạn không thấy ảnh thì SlideFiller cũng không lấy được. Với Google Drive, hãy chia sẻ file cho bất kỳ ai có link. Với đường dẫn trên máy, thông báo này nghĩa là file không còn hoặc không mở được.

### … không phải là ảnh {#picture-notapicture}

Link dẫn tới một trang web chứ không phải chính tấm ảnh, hoặc ô chỉ có chữ. Hãy dùng địa chỉ của ảnh. Nếu ô chứa đường dẫn trên máy, bật **Cho phép đường dẫn ảnh trên máy**.

### … ảnh quá lớn {#picture-toolarge}

File lớn hơn **Kích thước ảnh tối đa** trong [cài đặt](settings.md#network). Tăng giới hạn hoặc dùng file nhỏ hơn.

### … đường dẫn không đầy đủ {#picture-pathnotfull}

Ô chứa đường dẫn kiểu `anh\ha.jpg`. Hãy viết cả đường dẫn, ví dụ `D:\anh\ha.jpg`.

### … không cắt được ảnh {#picture-cropfailed}

File bị hỏng, hoặc không cách cắt nào tìm được thứ để bám vào, ví dụ khuôn mặt. Thêm một cách cắt kiểu **Vùng** vào cuối danh sách; kiểu này dùng được với mọi ảnh.

### … ứng dụng gặp lỗi khi xử lý ảnh {#picture-processingfailed}

Lỗi nằm ở SlideFiller, không phải ở ảnh của bạn. Nếu ứng dụng tìm được cách khác, slide vẫn có ảnh. Hãy [báo lỗi](faq.md#report-a-bug) kèm log.

### … không tìm thấy ảnh thay thế {#picture-fallbacknotfound}

File bạn chọn làm **Ảnh thay thế** không còn. Hàng nào không có ảnh dùng được sẽ giữ ảnh trên mẫu. Chọn lại file.

### Không có ảnh cho "Ảnh" {#picture-missing}

Không cột nào có ảnh dùng được ở hàng này. Phần còn lại của dòng cho biết vì sao từng cột không được, hoặc các cột đều trống.

### Phải dùng cách khác để có ảnh cho "Ảnh" {#picture-recovered}

Ứng dụng gặp lỗi với một cách tạo ảnh và đã tìm được cách khác. Xem lại slide để chắc rằng ảnh ổn.

## Văn bản {#text}

### Không có chữ cho 1 placeholder, để trống {#texts-missing}

Cảnh báo về một hàng. Mọi cột của placeholder đều trống ở hàng đó, hoặc có lỗi Excel như `#N/A`. Điền vào ô, hoặc gắn thêm một cột dự phòng.

### Đã bỏ liên kết tới slide khác trong file mẫu {#slide-links-removed}

Cảnh báo, một lần cho mỗi file. Slide mẫu có liên kết hoặc nút dẫn tới slide khác của file mẫu. Những slide đó không có trong file tạo ra nên liên kết bị bỏ. Liên kết tới trang web vẫn còn.

## Bắt đầu lượt chạy {#starting-a-run}

### Lượt chạy chưa có tên {#generation-namemissing}

Nhập **Tên lượt chạy** ở đầu trang.

### Đã có lượt chạy tên "NhanSu" {#generation-nametaken}

Chọn tên khác, hoặc xóa lượt chạy cũ ở Tiến độ hay Kết quả. Chữ hoa và chữ thường được coi như nhau.

### Có worksheet chưa tạo được {#generation-compilefailed}

Có gì đó đã thay đổi từ lần kiểm tra trước nên lượt chạy không bắt đầu. Bước 5 cho biết worksheet nào bị và vì sao.

## Ứng dụng {#the-app}

### Ổ C: đã đầy {#daemon-diskfull}

Không còn chỗ cho presentation, hoặc cho ảnh đang chờ đưa vào. Ứng dụng nói rõ là trường hợp nào. Dọn bớt ổ rồi tiếp tục.

### Ứng dụng không ghi được vào thư mục của nó {#daemon-notwritable}

SlideFiller lưu dữ liệu trong một [thư mục của tài khoản người dùng](install.md#remove-the-app) và không được phép ghi vào đó. Kiểm tra quyền của thư mục, và xem có chương trình bảo mật nào chặn ứng dụng không.

### Đã xảy ra lỗi ngoài dự kiến {#daemon-failed}

Một lỗi chưa ai lường trước. Bấm tiếp tục để thử lại. Nếu vẫn lỗi, sao chép log và [báo lỗi](faq.md#report-a-bug).

### Ứng dụng và dịch vụ của nó khác phiên bản {#protocol-unknownmessage}

SlideFiller có một phần chạy nền, và sau khi cập nhật phần đó vẫn là bản cũ. Thoát ứng dụng (từ khay, hoặc bằng Cmd+Q trên macOS) rồi mở lại. Nếu vẫn chưa được, khởi động lại máy.

### Có cài đặt nằm ngoài khoảng cho phép {#settings-outofrange}

Một con số trong cài đặt quá nhỏ hoặc quá lớn. Ô nhập cho biết giới hạn.

### Không kiểm tra được bản cập nhật {#update-checkfailed}

Không kết nối được tới GitHub. Kiểm tra mạng và [proxy](settings.md#network).

### Không tải được bản cập nhật {#update-downloadfailed}

Kết nối bị ngắt khi đang tải. Thử lại trong **Giới thiệu**, hoặc [cập nhật bằng tay](updates.md#if-updates-do-not-work).
