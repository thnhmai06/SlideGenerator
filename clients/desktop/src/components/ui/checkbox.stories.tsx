import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, userEvent, within } from "storybook/test";
import { Checkbox } from "@/components/ui/checkbox";
import { dark } from "@/components/ui/story-setup";

const meta = {
  component: Checkbox,
  args: { checked: false, onChange: fn(), children: "Lấy worksheet Lop10A" },
} satisfies Meta<typeof Checkbox>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Unchecked: Story = {
  play: async ({ args, canvasElement }) => {
    await userEvent.click(within(canvasElement).getByRole("checkbox", { name: "Lấy worksheet Lop10A" }));
    await expect(args.onChange).toHaveBeenCalledWith(true);
  },
};
export const Checked: Story = { args: { checked: true } };

export const Mixed: Story = {
  args: { mixed: true, children: undefined, label: "Chọn tất cả" },
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).getByRole("checkbox")).toBePartiallyChecked();
  },
};

export const Disabled: Story = { args: { disabled: true } };
export const Dark: Story = { ...dark, args: { checked: true } };
