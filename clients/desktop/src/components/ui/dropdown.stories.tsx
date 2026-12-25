import type { Meta, StoryObj } from "@storybook/react-vite";
import { useState } from "react";
import { expect, userEvent, waitFor, within } from "storybook/test";
import { Dropdown, type DropdownProps } from "@/components/ui/dropdown";
import { dark, width } from "@/components/ui/story-setup";

function Controlled(props: DropdownProps) {
  const [value, setValue] = useState(props.value);
  return <Dropdown {...props} value={value} onChange={setValue} />;
}

const meta = {
  component: Dropdown,
  args: {
    label: "Cách cắt",
    placeholder: "+ Thêm cách cắt",
    value: "Face",
    options: [
      { value: "Face", label: "Khuôn mặt" },
      { value: "Image", label: "Tỉ lệ ảnh" },
    ],
  },
  render: (args) => <Controlled {...args} />,
  decorators: [width(240)],
} satisfies Meta<typeof Dropdown>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Selected: Story = {};
export const Empty: Story = { args: { value: "" } };

export const Keyboard: Story = {
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    const trigger = canvas.getByRole("button");
    trigger.focus();
    await userEvent.keyboard("{Enter}");
    await waitFor(() => expect(canvas.getByRole("listbox", { name: "Cách cắt" })).toBeVisible());
    await userEvent.keyboard("{ArrowDown}{Enter}");
    await expect(trigger).toHaveTextContent("Tỉ lệ ảnh");
    await userEvent.keyboard("{Enter}{Escape}");
    await expect(canvas.queryByRole("listbox")).toBeNull();
  },
};

export const Dark: Story = {
  globals: dark.globals,
  decorators: [...dark.decorators],

  play: async ({ canvasElement }) => {
    await userEvent.click(within(canvasElement).getByRole("button"));
  },
};
