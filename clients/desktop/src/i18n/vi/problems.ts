import { fileName } from "@/lib/paths";
import type { problems as en } from "../en/problems";

const drive = (path: string) => (/^[A-Za-z]:/.test(path) ? `Ổ ${path.slice(0, 2).toUpperCase()}` : "Ổ chứa thư mục");
const again = "rồi bấm Tiếp tục.";
const kept = (now: { kept: boolean }) => (now.kept ? "Phần đã làm vẫn còn. " : "");
const picture = (source: string, why: string) => `${source}: ${why}`;

const short: typeof en.short = {
  "Workbook.NotFound": (p) => `Không tìm thấy ${fileName(p.path)}`,
  "Workbook.Locked": (p) => `${fileName(p.path)} đang được mở ở chương trình khác`,
  "Workbook.Corrupt": (p) => `Không đọc được ${fileName(p.path)}`,
  "Workbook.PasswordRequired": (p) => `${fileName(p.path)} cần mật khẩu`,
  "Workbook.WrongPassword": (p) => `Mật khẩu của ${fileName(p.path)} không còn đúng`,
  "Workbook.NoRows": (p) => `${fileName(p.path)} không có hàng nào để dùng`,
  "Worksheet.NotFound": (p) => `Không tìm thấy worksheet “${p.worksheet}” trong ${fileName(p.path)}`,
  "Worksheet.InvalidRowFilter": (p) => `Phần hàng chọn ở “${p.worksheet}” không hợp lệ`,
  "Worksheet.NoRows": (p) => `“${p.worksheet}” không có hàng nào để dùng`,
  "Worksheet.ColumnNotFound": (p) => `Không có cột “${p.column}” trong worksheet`,
  "Worksheet.DuplicateColumn": (p) => `Có hai cột “${p.column}”, dùng cột đầu tiên`,
  "Template.NotFound": (p) => `Không tìm thấy file mẫu ${fileName(p.path)}`,
  "Template.Locked": (p) => `File mẫu ${fileName(p.path)} đang được mở ở chương trình khác`,
  "Template.Corrupt": (p) => `Không đọc được file mẫu ${fileName(p.path)}`,
  "Template.PasswordProtected": (p) => `File mẫu ${fileName(p.path)} có mật khẩu`,
  "Template.InvalidSlide": (p) => `File mẫu ${fileName(p.path)} không còn slide ${p.slide}`,
  "Template.NothingToReplace": () => "Không có gì trên slide mẫu được thay",
  "Template.ShapeNotFound": (p) => `Slide mẫu không có shape ảnh “${p.shape}”`,
  "Template.PlaceholderNotFound": (p) => `Slide mẫu không có placeholder “${p.placeholder}”`,
  "Template.Changed": (p) => `File mẫu ${fileName(p.path)} đã bị sửa`,
  "Presentation.Locked": (p) => `${fileName(p.path)} đang được mở ở chương trình khác`,
  "Presentation.FolderNotWritable": () => "Không ghi được vào thư mục kết quả",
  "Presentation.OverwritesInput": (p) => `${fileName(p.path)} cũng là file mẫu của lượt chạy này`,
  "Presentation.UsedByAnotherRun": (p) => `Lượt chạy khác đang tạo ${fileName(p.path)}`,
  "Presentation.WillOverwrite": (p) => `Ghi đè ${fileName(p.path)}`,
  "Picture.LinkUnreachable": (p) => picture(p.source, `không tải được${p.status ? ` (${p.status})` : ""}`),
  "Picture.NotAPicture": (p) => picture(p.source, "không phải là ảnh"),
  "Picture.TooLarge": (p) => picture(p.source, "ảnh quá lớn"),
  "Picture.PathNotFull": (p) => picture(p.source, "đường dẫn không đầy đủ"),
  "Picture.CropFailed": (p) => picture(p.source, "không cắt được ảnh"),
  "Picture.ProcessingFailed": (p) => picture(p.source, "ứng dụng gặp lỗi khi xử lý ảnh"),
  "Picture.FallbackNotFound": (p) => picture(p.path, "không tìm thấy ảnh thay thế"),
  "Generation.NameMissing": () => "Lượt chạy chưa có tên",
  "Generation.NameTaken": (p) => `Đã có lượt chạy tên “${p.name}”`,
  "Generation.CompileFailed": () => "Có worksheet chưa tạo được",
  "Settings.OutOfRange": () => "Có cài đặt nằm ngoài khoảng cho phép",
  "Update.CheckFailed": () => "Không kiểm tra được bản cập nhật",
  "Update.DownloadFailed": () => "Không tải được bản cập nhật",
  "Protocol.UnknownMessage": () => "Ứng dụng và dịch vụ của nó khác phiên bản",
  "Protocol.InvalidBody": () => "Ứng dụng và dịch vụ của nó khác phiên bản",
  "Daemon.DiskFull": (p) => `${drive(p.path)} đã đầy`,
  "Daemon.NotWritable": () => "Ứng dụng không ghi được vào thư mục của nó",
  "Daemon.Failed": () => "Đã xảy ra lỗi ngoài dự kiến",
};

const help: typeof en.help = {
  "Workbook.NotFound": () => `Đưa file về chỗ cũ ${again}`,
  "Workbook.Locked": () => `Đóng file ${again}`,
  "Workbook.Corrupt": () => `File có thể bị hỏng. Mở và lưu lại bằng Excel ${again}`,
  "Workbook.PasswordRequired": () => `Gỡ mật khẩu khỏi file ${again}`,
  "Workbook.WrongPassword": () => `Đặt lại mật khẩu cũ cho file ${again}`,
  "Worksheet.NotFound": () => `Worksheet có thể đã bị đổi tên hoặc bị xóa. Khôi phục worksheet ${again}`,
  "Template.NotFound": () => `Đưa file mẫu về chỗ cũ ${again}`,
  "Template.Locked": () => `Đóng file mẫu ${again}`,
  "Template.Corrupt": () => `File có thể bị hỏng. Mở và lưu lại bằng PowerPoint ${again}`,
  "Template.InvalidSlide": () => `Slide mẫu có thể đã bị xóa. Khôi phục slide ${again}`,
  "Template.PasswordProtected": () => `Ứng dụng không mở được file mẫu có mật khẩu. Gỡ mật khẩu ${again}`,
  "Template.Changed": () =>
    "File mẫu không còn khớp với phần đang làm dở. Khôi phục file mẫu cũ rồi bấm Tiếp tục, hoặc dừng và tạo lượt chạy mới.",
  "Presentation.Locked": (_, now) => `${kept(now)}Đóng file ${again}`,
  "Presentation.FolderNotWritable": (p) =>
    `Cắm lại ổ nếu thư mục nằm trên ổ rời, kiểm tra quyền ghi của thư mục ${p.path} ${again}`,
  "Daemon.DiskFull": (p, now) =>
    `${now.inApp ? `${drive(p.path)} chứa ảnh đang chờ đưa vào presentation, không phải nơi lưu kết quả. ` : "Không còn chỗ để lưu presentation. "}${kept(now)}Dọn bớt ổ này ${again}`,
  "Daemon.NotWritable": (p, now) => `${kept(now)}Kiểm tra quyền ghi của thư mục ${p.path} ${again}`,
  "Daemon.Failed": () => "Bấm Tiếp tục để thử lại. Nếu vẫn lỗi, sao chép log để báo lỗi.",
};

export const problems: typeof en = { short, help };
