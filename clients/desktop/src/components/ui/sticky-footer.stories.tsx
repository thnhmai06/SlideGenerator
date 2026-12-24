import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, within } from "storybook/test";
import { Button } from "@/components/ui/button";
import { StickyFooter } from "@/components/ui/sticky-footer";
import { dark, keptColors, width } from "@/components/ui/story-setup";

const meta = {
  component: StickyFooter,
  args: {
    summary: (
      <>
        <span>02 workbook</span>
        <span>03 presentation</span>
        <span>96 slide</span>
      </>
    ),
    children: <Button variant="primary">Chạy</Button>,
  },
  decorators: [width(640)],
  parameters: keptColors,
} satisfies Meta<typeof StickyFooter>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Totals: Story = {
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).getByRole("button", { name: "Chạy" })).toBeVisible();
  },
};
export const Dark: Story = { globals: dark.globals, decorators: [width(640), ...dark.decorators] };
