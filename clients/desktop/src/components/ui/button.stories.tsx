import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, userEvent, within } from "storybook/test";
import { Button } from "@/components/ui/button";
import { Icon } from "@/components/ui/icon";
import { dark, keptColors } from "@/components/ui/story-setup";

const meta = {
  component: Button,
  args: { children: "Thêm workbook", onClick: fn() },
  parameters: keptColors,
} satisfies Meta<typeof Button>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Primary: Story = {
  args: { variant: "primary" },
  play: async ({ args, canvasElement }) => {
    await userEvent.click(within(canvasElement).getByRole("button", { name: "Thêm workbook" }));
    await expect(args.onClick).toHaveBeenCalledOnce();
  },
};

export const All: Story = {
  render: () => (
    <div style={{ display: "flex", gap: 8, alignItems: "center" }}>
      <Button variant="primary">
        <Icon name="add" size={16} />
        <span>Tạo mới</span>
      </Button>
      <Button>Hủy</Button>
      <Button variant="danger">Dừng</Button>
      <Button className="sg-btn--sm">Xóa tìm kiếm và bộ lọc</Button>
      <Button variant="primary" disabled>
        Chạy
      </Button>
    </div>
  ),
};

export const Dark: Story = { ...All, ...dark };
