---
title: Cài SlideFiller
sidebar_label: Cài đặt ứng dụng
---

SlideFiller không có trình cài đặt. Bạn tải một gói về, giải nén vào nơi muốn để ứng dụng rồi mở từ đó.

## Tải về {#download}

Lấy file cho hệ điều hành của bạn từ [bản phát hành mới nhất](https://github.com/thnhmai06/SlideFiller/releases/latest).

| Hệ điều hành | Bộ xử lý | File |
|---|---|---|
| Windows | Intel hoặc AMD | [`SlideFiller-win-x64-Portable.zip`](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-win-x64-Portable.zip) |
| Windows | ARM | [`SlideFiller-win-arm64-Portable.zip`](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-win-arm64-Portable.zip) |
| macOS | Apple silicon (dòng M) | [`SlideFiller-osx-arm64-Portable.zip`](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-osx-arm64-Portable.zip) |
| macOS | Intel | [`SlideFiller-osx-x64-Portable.zip`](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-osx-x64-Portable.zip) |
| Linux | Intel hoặc AMD | [`SlideFiller-linux-x64.AppImage`](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-linux-x64.AppImage) |
| Linux | ARM | [`SlideFiller-linux-arm64.AppImage`](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-linux-arm64.AppImage) |

## Mở lần đầu {#open-it-the-first-time}

Các gói chưa được ký số nên hệ điều hành sẽ hỏi trước khi mở. Chỉ tải SlideFiller từ trang ở trên.

### Windows

1. Giải nén file `.zip` vào thư mục bạn có quyền ghi, ví dụ trong thư mục người dùng của bạn. Khi cập nhật, ứng dụng sẽ thay các file ở đó.
2. Mở **SlideFiller**.
3. Nếu Windows hiện "Windows protected your PC", chọn **More info** rồi **Run anyway**.

### macOS

1. Giải nén file `.zip` và chuyển **SlideFiller** vào **Applications**.
2. Nếu macOS báo ứng dụng bị hỏng hoặc không kiểm tra được, chạy lệnh này một lần trong Terminal:

   ```bash
   xattr -dr com.apple.quarantine /Applications/SlideFiller.app
   ```

3. Mở **SlideFiller**.

### Linux

1. Cấp quyền chạy cho file:

   ```bash
   chmod +x SlideFiller-*.AppImage
   ```

2. Mở file.

## Chuyển sang tiếng Việt {#change-the-language}

Lần đầu mở, ứng dụng dùng tiếng Anh. Mở **Settings** ở góc trên bên phải, chọn **Appearance**, đổi **Language** thành **Tiếng Việt**. Ngôn ngữ đổi ngay.

## Gỡ ứng dụng {#remove-the-app}

Thoát SlideFiller rồi xóa ứng dụng. Cài đặt, lượt chạy và nhật ký nằm trong một thư mục riêng. Nếu không muốn giữ, xóa cả thư mục đó:

| Hệ điều hành | Thư mục |
|---|---|
| Windows | `%LOCALAPPDATA%\SlideFiller` |
| macOS | `~/Library/Application Support/SlideFiller` |
| Linux | `~/.local/share/SlideFiller` |

Các presentation đã tạo nằm ở vị trí lưu bạn chọn. Gỡ ứng dụng không ảnh hưởng tới chúng.
