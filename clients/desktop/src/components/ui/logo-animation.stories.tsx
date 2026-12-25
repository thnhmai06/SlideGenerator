import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, within } from "storybook/test";
import { LogoAnimation } from "@/components/ui/logo-animation";
import { dark } from "@/components/ui/story-setup";

const meta = { component: LogoAnimation, args: { alt: "SlideFiller", width: 460, delay: 0 } } satisfies Meta<
  typeof LogoAnimation
>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Splash: Story = {};

export const Interactive: Story = {
  args: { interactive: true, width: 300 },
  play: async ({ canvasElement }) => {
    const logo = within(canvasElement).getByRole("button", { name: "SlideFiller" });
    logo.focus();
    await userEvent.keyboard("{Enter}");
    await expect(logo).toHaveFocus();
  },
};

export const Dark: Story = { ...dark };
