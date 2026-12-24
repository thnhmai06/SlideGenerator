import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, within } from "storybook/test";
import { type Status, StatusBadge } from "@/components/ui/status-badge";
import { dark, keptColors } from "@/components/ui/story-setup";

const labels: Record<Status, string> = {
  Pending: "Đang chờ",
  Running: "Đang chạy",
  Paused: "Tạm dừng",
  Complete: "Xong",
  Failed: "Lỗi",
  Cancelled: "Đã dừng",
  Skipped: "Bỏ qua",
  Waiting: "Chờ",
  Processing: "Đang xử lý",
  Done: "Xong",
  Error: "Lỗi",
};

const meta = {
  component: StatusBadge,
  args: { status: "Running", label: "Đang chạy" },
} satisfies Meta<typeof StatusBadge>;
export default meta;
type Story = StoryObj<typeof meta>;

export const All: Story = {
  parameters: keptColors,
  render: () => (
    <div style={{ display: "flex", flexWrap: "wrap", gap: 8, width: 360 }}>
      {(Object.keys(labels) as Status[]).map((status) => (
        <StatusBadge key={status} status={status} label={labels[status]} />
      ))}
    </div>
  ),
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).getByText("Đang chờ")).toHaveAttribute("data-status", "Pending");
  },
};
export const Busy: Story = { args: { label: "Đang tải ảnh", role: "status" } };
export const Dark: Story = { ...All, ...dark };
