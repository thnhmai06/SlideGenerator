import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, userEvent, within } from "storybook/test";
import { SlideThumb } from "@/components/ui/slide-thumb";
import { dark, width } from "@/components/ui/story-setup";
import { shapes } from "@/components/ui/story-shapes";

const meta = {
  component: SlideThumb,
  args: { index: 1, label: "Slide 1", shapes, onSelect: fn() },
  decorators: [width(140)],
} satisfies Meta<typeof SlideThumb>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Idle: Story = {
  play: async ({ args, canvasElement }) => {
    await userEvent.click(within(canvasElement).getByRole("button"));
    await expect(args.onSelect).toHaveBeenCalledOnce();
  },
};
export const Selected: Story = { args: { selected: true, title: "Bấm để xem trước" } };
export const Dark: Story = {
  args: { selected: true },
  globals: dark.globals,
  decorators: [width(140), ...dark.decorators],
};
