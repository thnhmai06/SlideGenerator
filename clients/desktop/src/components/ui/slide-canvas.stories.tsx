import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, userEvent, within } from "storybook/test";
import { SlideCanvas } from "@/components/ui/slide-canvas";
import { dark, width } from "@/components/ui/story-setup";
import { shapes } from "@/components/ui/story-shapes";

const meta = {
  component: SlideCanvas,
  args: { shapes, label: "Slide mẫu" },
  decorators: [width(420)],
} satisfies Meta<typeof SlideCanvas>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Drawing: Story = {
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).getByRole("img", { name: "Slide mẫu" })).toBeVisible();
  },
};

export const Picking: Story = {
  args: { pick: { selected: "photo", label: (name) => `Chọn shape hình ảnh ${name}`, onPick: fn() } },
  play: async ({ args, canvasElement }) => {
    const shape = within(canvasElement).getByRole("button", { name: "Chọn shape hình ảnh Ảnh học sinh" });
    await expect(shape).toHaveAttribute("aria-pressed", "true");
    await userEvent.click(shape);
    await expect(args.pick?.onPick).toHaveBeenCalledWith("photo");
  },
};

export const Dark: Story = { args: Picking.args, globals: dark.globals, decorators: [width(420), ...dark.decorators] };
