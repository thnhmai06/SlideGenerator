import type { Meta, StoryObj } from "@storybook/react-vite";
import { useState } from "react";
import { expect, userEvent, within } from "storybook/test";
import { Segmented, type SegmentedProps } from "@/components/ui/segmented";
import { dark, keptColors } from "@/components/ui/story-setup";

function Controlled(props: SegmentedProps<string>) {
  const [value, setValue] = useState(props.value);
  return <Segmented {...props} value={value} onChange={setValue} />;
}

const meta = {
  component: Segmented,
  args: {
    label: "Nội dung cần lấy",
    value: "all",
    options: [
      { value: "all", label: "Tất cả" },
      { value: "range", label: "Khoảng" },
      { value: "block", label: "Chia phần" },
    ],
  },
  render: (args) => <Controlled {...args} />,
} satisfies Meta<typeof Segmented>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Arrows: Story = {
  parameters: keptColors,
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    canvas.getByRole("radio", { name: "Tất cả" }).focus();
    await userEvent.keyboard("{ArrowLeft}");
    await expect(canvas.getByRole("radio", { name: "Chia phần" })).toHaveFocus();
    await expect(canvas.getByRole("radio", { name: "Chia phần" })).toBeChecked();
  },
};
export const Small: Story = {
  parameters: keptColors,
  args: { size: "sm" },
};
export const Dark: Story = { ...dark };
