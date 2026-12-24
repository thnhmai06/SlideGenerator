import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, userEvent, waitFor, within } from "storybook/test";
import { DropZone } from "@/components/ui/drop-zone";
import { Icon } from "@/components/ui/icon";
import { dark, keptColors, width } from "@/components/ui/story-setup";

const meta = {
  component: DropZone,
  args: {
    label: "Kéo workbook dữ liệu vào đây",
    hint: "Cho phép thả nhiều file. Hỗ trợ: .xls, .xlsx, .xltx, .xlsb, .csv, .tsv",
    action: (
      <>
        <Icon name="add" size={16} />
        <span>Thêm workbook</span>
      </>
    ),
    onPick: fn(),
    onFiles: fn(),
  },
  decorators: [width(640)],
  parameters: keptColors,
} satisfies Meta<typeof DropZone>;
export default meta;
type Story = StoryObj<typeof meta>;

export const PickAndDrop: Story = {
  play: async ({ args, canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByRole("button", { name: "Thêm workbook" }));
    await expect(args.onPick).toHaveBeenCalledOnce();
    const dataTransfer = new DataTransfer();
    dataTransfer.items.add(new File([""], "DiemHK2.xlsx"));
    const target = canvas.getByText("Kéo workbook dữ liệu vào đây");
    target.dispatchEvent(new DragEvent("drop", { bubbles: true, dataTransfer }));
    await waitFor(() => expect(args.onFiles).toHaveBeenCalledWith(["DiemHK2.xlsx"]));
  },
};
export const Dark: Story = { globals: dark.globals, decorators: [...dark.decorators] };
