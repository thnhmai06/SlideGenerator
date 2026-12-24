import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, userEvent, within } from "storybook/test";
import { SettingRow } from "@/components/ui/setting-row";
import { dark, keptColors, width } from "@/components/ui/story-setup";
import { Switch } from "@/components/ui/switch";

const meta = {
  component: SettingRow,
  args: {
    title: "Đóng xuống khay",
    description: "Nút Đóng sẽ thu nhỏ cửa sổ xuống khay hệ thống.",
    control: <Switch aria-label="Đóng xuống khay" checked />,
    onToggle: fn(),
  },
  decorators: [width(520)],
} satisfies Meta<typeof SettingRow>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Toggle: Story = {
  parameters: keptColors,
  play: async ({ args, canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByText("Đóng xuống khay"));
    await userEvent.click(canvas.getByRole("switch"));
    await expect(args.onToggle).toHaveBeenCalledOnce();
  },
};
export const Dark: Story = { globals: dark.globals, decorators: [...dark.decorators] };
