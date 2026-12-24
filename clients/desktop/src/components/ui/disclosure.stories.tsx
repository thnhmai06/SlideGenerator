import type { Meta, StoryObj } from "@storybook/react-vite";
import { useState } from "react";
import { expect, userEvent, within } from "storybook/test";
import { Disclosure, type DisclosureProps } from "@/components/ui/disclosure";
import { dark, width } from "@/components/ui/story-setup";

function Controlled(props: DisclosureProps) {
  const [open, setOpen] = useState(props.open ?? false);
  return <Disclosure {...props} open={open} onToggle={() => setOpen(!open)} />;
}

const meta = {
  component: Disclosure,
  args: { title: "Có gì mới", children: "Tiếp tục một lượt chạy từ slide đã lưu." },
  render: (args) => <Controlled {...args} />,
  decorators: [width(420)],
} satisfies Meta<typeof Disclosure>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Keyboard: Story = {
  play: async ({ canvasElement }) => {
    const head = within(canvasElement).getByRole("button", { name: "Có gì mới" });
    head.focus();
    await userEvent.keyboard("{Enter}");
    await expect(head).toHaveAttribute("aria-expanded", "true");
    await expect(within(canvasElement).getByText("Tiếp tục một lượt chạy từ slide đã lưu.")).toBeVisible();
  },
};
export const Numbered: Story = { args: { badge: 1, summary: "2 workbook", tone: "error", open: true } };
export const Dark: Story = { args: { open: true }, globals: dark.globals, decorators: [...dark.decorators] };
