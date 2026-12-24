import type { Meta, StoryObj } from "@storybook/react-vite";
import { Skeleton } from "@/components/ui/skeleton";
import { dark, width } from "@/components/ui/story-setup";

const meta = { component: Skeleton, decorators: [width(320)] } satisfies Meta<typeof Skeleton>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Panel: Story = { args: { height: 86, radius: "var(--radius-panel)" } };
export const Dark: Story = { ...Panel, globals: dark.globals, decorators: [width(320), ...dark.decorators] };
