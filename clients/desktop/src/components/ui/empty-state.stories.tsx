import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, within } from "storybook/test";
import { Button } from "@/components/ui/button";
import { EmptyState } from "@/components/ui/empty-state";
import { dark, keptColors } from "@/components/ui/story-setup";

const meta = {
  component: EmptyState,
  args: {
    icon: "running",
    title: "Không có lượt chạy nào đang chạy",
    action: <Button variant="primary">Tạo mới</Button>,
  },
  parameters: keptColors,
} satisfies Meta<typeof EmptyState>;
export default meta;
type Story = StoryObj<typeof meta>;

export const WithAction: Story = {
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).getByRole("heading")).toHaveTextContent("Không có lượt chạy nào đang chạy");
  },
};
export const Dark: Story = { ...dark };
