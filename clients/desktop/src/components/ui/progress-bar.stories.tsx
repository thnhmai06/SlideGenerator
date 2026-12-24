import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, within } from "storybook/test";
import { ProgressBar } from "@/components/ui/progress-bar";
import { dark, width } from "@/components/ui/story-setup";

const meta = {
  component: ProgressBar,
  args: { label: "Tiến độ DiemHK2" },
  decorators: [width(320)],
} satisfies Meta<typeof ProgressBar>;
export default meta;
type Story = StoryObj<typeof meta>;

const shows =
  (now: string | null): NonNullable<Story["play"]> =>
  async ({ canvasElement }) => {
    const bar = within(canvasElement).getByRole("progressbar", { name: "Tiến độ DiemHK2" });
    await expect(bar.getAttribute("aria-valuenow")).toBe(now);
  };

export const Unknown: Story = { play: shows(null) };
export const Zero: Story = { args: { value: 0, total: 96 }, play: shows("0") };
export const Partial: Story = { args: { value: 41, total: 96 }, play: shows("41") };
export const Full: Story = { args: { value: 96, total: 96 }, play: shows("96") };
export const Dark: Story = { ...Partial, globals: dark.globals, decorators: [width(320), ...dark.decorators] };
