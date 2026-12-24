import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, within } from "storybook/test";
import { Notice } from "@/components/ui/notice";
import { dark, width } from "@/components/ui/story-setup";

const meta = {
  component: Notice,
  args: { children: "Không thấy file workbook." },
  decorators: [width(420)],
} satisfies Meta<typeof Notice>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Danger: Story = {
  args: { tone: "danger" },
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).getByRole("alert")).toHaveTextContent("Không thấy file workbook.");
  },
};

export const Tones: Story = {
  render: () => (
    <div style={{ display: "flex", flexDirection: "column", gap: 8 }}>
      <Notice tone="info">Đã thêm 2 workbook.</Notice>
      <Notice tone="ok">Lượt chạy đã xong.</Notice>
      <Notice tone="warn">Đã có file này trong thư mục.</Notice>
      <Notice tone="danger">Không thấy file workbook.</Notice>
    </div>
  ),
};
export const Dark: Story = { render: Tones.render, globals: dark.globals, decorators: [...dark.decorators] };
