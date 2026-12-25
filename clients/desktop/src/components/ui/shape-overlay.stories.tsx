import type { Meta, StoryObj } from "@storybook/react-vite";
import { ShapeOverlay } from "@/components/ui/shape-overlay";
import { dark } from "@/components/ui/story-setup";

const meta = {
  component: ShapeOverlay,
  args: { state: "unassigned", style: { width: 160, height: 100 } },
} satisfies Meta<typeof ShapeOverlay>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Unassigned: Story = {};
export const Assigned: Story = { args: { state: "assigned" } };
export const Dark: Story = { ...dark, args: { state: "assigned" } };
