import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, userEvent, within } from "storybook/test";
import { ConfirmDialog } from "@/components/ui/confirm-dialog";
import { Icon } from "@/components/ui/icon";
import { dark, keptColors } from "@/components/ui/story-setup";

const meta = {
  component: ConfirmDialog,
  args: {
    title: "Hủy thay đổi?",
    icon: <Icon name="delete" size={20} />,
    closeLabel: "Đóng",
    confirmLabel: "Hủy thay đổi",
    cancelLabel: "Giữ lại",
    onConfirm: fn(),
    onCancel: fn(),
    children: "Các thay đổi chưa lưu sẽ mất.",
  },
  decorators: [
    (Story) => (
      <div style={{ position: "relative", width: 640, height: 320 }}>
        <Story />
      </div>
    ),
  ],
  parameters: keptColors,
} satisfies Meta<typeof ConfirmDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Danger: Story = {
  play: async ({ args, canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByRole("button", { name: "Hủy thay đổi" }));
    await expect(args.onConfirm).toHaveBeenCalledOnce();
    await userEvent.click(canvas.getByRole("button", { name: "Giữ lại" }));
    await expect(args.onCancel).toHaveBeenCalledOnce();
  },
};
export const Primary: Story = { args: { danger: false, title: "Lưu các thay đổi?", confirmLabel: "Lưu" } };
export const Dark: Story = { globals: dark.globals, decorators: [...dark.decorators] };
