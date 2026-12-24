import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, within } from "storybook/test";
import { dark } from "@/components/ui/story-setup";
import { ThemeOption } from "@/components/ui/theme-option";

const meta = {
  component: ThemeOption,
  args: {
    checked: true,
    children: "Sáng",
    preview: <span style={{ display: "block", width: 64, height: 40, background: "#ffffff", borderRadius: 6 }} />,
  },
} satisfies Meta<typeof ThemeOption>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Checked: Story = {
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).getByRole("button", { name: "Sáng" })).toHaveAttribute("aria-pressed", "true");
  },
};
export const Unchecked: Story = { args: { checked: false, children: "Tối" } };
export const Dark: Story = { ...dark };
