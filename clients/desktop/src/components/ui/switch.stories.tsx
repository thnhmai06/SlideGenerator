import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, userEvent, within } from "storybook/test";
import { dark } from "@/components/ui/story-setup";
import { Switch } from "@/components/ui/switch";

const meta = {
  component: Switch,
  args: { "aria-label": "Sử dụng Proxy", checked: false, onChange: fn() },
} satisfies Meta<typeof Switch>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Off: Story = {
  play: async ({ args, canvasElement }) => {
    const control = within(canvasElement).getByRole("switch", { name: "Sử dụng Proxy" });
    control.focus();
    await userEvent.keyboard(" ");
    await expect(args.onChange).toHaveBeenCalledWith(true);
  },
};
export const On: Story = { args: { checked: true } };
export const Disabled: Story = { args: { disabled: true } };
export const Dark: Story = { ...dark, args: { checked: true } };
