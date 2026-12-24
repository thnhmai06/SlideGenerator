import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";
import { Input } from "@/components/ui/input";
import { dark } from "@/components/ui/story-setup";

const meta = {
  component: Input,
  args: { "aria-label": "Tên lượt chạy", defaultValue: "DiemHK2" },
} satisfies Meta<typeof Input>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Text: Story = {
  play: async ({ canvasElement }) => {
    const input = within(canvasElement).getByRole("textbox", { name: "Tên lượt chạy" });
    await userEvent.type(input, " lớp 10");
    await expect(input).toHaveValue("DiemHK2 lớp 10");
  },
};
export const Mono: Story = { args: { mono: true, defaultValue: "proxy.local:8080" } };
export const Invalid: Story = { args: { "aria-invalid": true } };
export const Dark: Story = { ...dark };
