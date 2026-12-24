import type { Meta, StoryObj } from "@storybook/react-vite";
import { type CSSProperties, useState } from "react";
import { expect, userEvent, waitFor, within } from "storybook/test";
import { Icon } from "@/components/ui/icon";
import { dark, keptColors } from "@/components/ui/story-setup";
import { TabPill, type TabPillProps } from "@/components/ui/tab-pill";

// The count and the dot belong to the top bar, which puts them in the labels; these mirror it.
function tabs(count: number, fresh: boolean): TabPillProps["tabs"] {
  const text = count.toLocaleString("vi-VN");
  const fit = { "--fit": `calc(${text.length}ch + 12px)` } as CSSProperties;
  return [
    { id: "create", label: "Tạo mới", icon: (on) => <Icon name="add" size={16} filled={on} /> },
    {
      id: "progress",
      label: (
        <span>
          Tiến độ
          <span
            className={count ? "kit-count" : "kit-count is-none"}
            aria-hidden={count ? undefined : true}
            style={fit}
          >
            {text}
          </span>
        </span>
      ),
      icon: (on) => <Icon name="running" size={16} filled={on} />,
    },
    {
      id: "results",
      label: (
        <span>
          Kết quả
          <span
            className={fresh ? "kit-newdot" : "kit-newdot is-none"}
            role="img"
            aria-label="Có kết quả mới"
            aria-hidden={fresh ? undefined : true}
          />
        </span>
      ),
      icon: (on) => <Icon name="result" size={16} filled={on} />,
    },
  ];
}

function Controlled(props: TabPillProps) {
  const [value, setValue] = useState(props.value);
  return <TabPill {...props} value={value} onChange={setValue} />;
}

const meta = {
  component: TabPill,
  args: { value: "create", tabs: tabs(0, false) },
  render: (args) => <Controlled {...args} />,
  parameters: keptColors,
} satisfies Meta<typeof TabPill>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Switching: Story = {
  play: async ({ canvasElement }) => {
    const results = within(canvasElement).getByRole("tab", { name: "Kết quả" });
    await userEvent.click(results);
    await expect(results).toHaveAttribute("aria-selected", "true");
    const indicator = canvasElement.querySelector(".sg-tabpill__ind") as HTMLElement;
    await waitFor(() => expect(indicator.style.left).toBe(`${results.offsetLeft}px`));
  },
};
export const One: Story = { args: { value: "progress", tabs: tabs(1, false) } };
export const Many: Story = { args: { value: "progress", tabs: tabs(99, true) } };
export const Thousand: Story = { args: { value: "create", tabs: tabs(1000, true) } };
export const Dark: Story = { args: { value: "progress", tabs: tabs(99, true) }, ...dark };
