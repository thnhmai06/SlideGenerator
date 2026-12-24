import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fireEvent, waitFor, within } from "storybook/test";
import { dark, width } from "@/components/ui/story-setup";
import { VirtualList } from "@/components/ui/virtual-list";

const meta = {
  component: VirtualList,
  args: {
    count: 10_000,
    "aria-label": "Các hàng của Lop10A",
    itemHeight: () => 28,
    renderItem: (index: number) => <span>Hàng {index + 1}</span>,
  },
  decorators: [width(320)],
} satisfies Meta<typeof VirtualList>;
export default meta;
type Story = StoryObj<typeof meta>;

export const TenThousand: Story = {
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await expect(canvas.getAllByRole("listitem").length).toBeLessThan(30);
    const list = canvas.getByRole("list");
    list.scrollTop = 28 * 5000;
    await fireEvent.scroll(list);
    await waitFor(() => expect(canvas.getByText("Hàng 5001")).toBeVisible());
    await expect(canvas.getAllByRole("listitem").length).toBeLessThan(30);
  },
};
export const Dark: Story = { globals: dark.globals, decorators: [width(320), ...dark.decorators] };
