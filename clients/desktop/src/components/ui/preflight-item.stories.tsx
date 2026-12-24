import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, within } from "storybook/test";
import { PreflightItem } from "@/components/ui/preflight-item";
import { dark, keptColors, width } from "@/components/ui/story-setup";

const meta = {
  component: PreflightItem,
  args: { level: "ok", levelLabel: "Hợp lệ", path: "D:\\Slides\\DiemHK2\\Lop10A.pptx", aside: "32 slide" },
  decorators: [width(560)],
} satisfies Meta<typeof PreflightItem>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Ok: Story = {
  args: { source: "Từ worksheet Lop10A" },
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).getByRole("img", { name: "Hợp lệ" })).toBeVisible();
  },
};

export const Warn: Story = {
  parameters: keptColors,
  args: {
    level: "warn",
    levelLabel: "Cảnh báo",
    problem: "Sẽ ghi đè file có sẵn",
    hint: "Đã có file này trong thư mục; lượt chạy mới sẽ thay thế nó.",
  },
};

export const Block: Story = {
  parameters: keptColors,
  args: {
    level: "block",
    levelLabel: "Bị chặn",
    problem: "Không tìm thấy workbook",
    hint: "Không thấy file workbook. Đưa file về chỗ cũ, hoặc xóa workbook này rồi thêm file khác.",
  },
};

export const LongPath: Story = {
  parameters: keptColors,
  args: {
    ...Warn.args,
    path: "D:\\TruongTHPTChuyen\\NamHoc2026-2027\\HocKy2\\BaoCaoTongKetDiemSoHocSinhKhoiMuoiToanTruong\\Lop10A.pptx",
  },
  decorators: [width(280)],
  play: async ({ canvasElement }) => {
    const item = canvasElement.querySelector(".sg-preflight") as HTMLElement;
    await expect(item.scrollWidth).toBeLessThanOrEqual(item.clientWidth);
  },
};

export const Dark: Story = { args: Block.args, globals: dark.globals, decorators: [...dark.decorators] };
