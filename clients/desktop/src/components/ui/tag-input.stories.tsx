import type { Meta, StoryObj } from "@storybook/react-vite";
import { useState } from "react";
import { expect, userEvent, waitFor, within } from "storybook/test";
import { dark, keptColors, width } from "@/components/ui/story-setup";
import { TagInput, type TagInputProps } from "@/components/ui/tag-input";

function Controlled(props: TagInputProps) {
  const [value, setValue] = useState(props.value);
  return <TagInput {...props} value={value} onChange={setValue} />;
}

const columns = ["Họ và tên", "Ảnh", "Ảnh cũ", "Lớp", "Điểm trung bình"];

const meta = {
  component: TagInput,
  args: {
    label: "Cột điền vào {{HoTen}}",
    placeholder: "Cột chứa nội dung muốn điền vào",
    value: [],
    suggestions: columns,
    tagLabel: (name: string, rank: number) => `${rank} ${name}, sửa cột`,
    removeLabel: (name: string) => `Bỏ cột ${name}`,
    selectionLabel: (names: string[]) => `Đang chọn cột ${names.join(", ")}`,
    takenText: "Cột này đã được chọn.",
    missingText: "Cột không tồn tại.",
  },
  render: (args) => <Controlled {...args} />,
  decorators: [width(420)],
  parameters: { layout: "padded" },
} satisfies Meta<typeof TagInput>;
export default meta;
type Story = StoryObj<typeof meta>;

const tagNames = (canvasElement: HTMLElement) =>
  [...canvasElement.querySelectorAll("[data-tag]")].map((tag) => tag.getAttribute("data-tag"));

export const Empty: Story = {};
export const One: Story = { args: { value: ["Ảnh"] } };
export const Many: Story = { args: { value: columns } };

export const Unknown: Story = {
  parameters: keptColors,
  args: { value: ["Ngày sinh"] },
  play: async ({ canvasElement }) => {
    await expect(within(canvasElement).getByRole("alert")).toHaveTextContent("Cột không tồn tại.");
  },
};

export const LongName: Story = {
  args: {
    value: ["Đường dẫn ảnh chân dung của học sinh chụp đầu năm học 2026-2027 do giáo viên chủ nhiệm gửi về trường"],
  },
};

export const Suggesting: Story = {
  args: { value: ["Ảnh"] },
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.type(canvas.getByRole("combobox"), "anh");
    await waitFor(() => expect(canvas.getByRole("listbox")).toBeVisible());
    await expect(canvas.getByRole("option", { name: "Ảnh cũ" })).toBeVisible();
  },
};

export const Keyboard: Story = {
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    const input = canvas.getByRole("combobox");
    await userEvent.tab();
    await expect(input).toHaveFocus();
    await userEvent.keyboard("lop{Enter}anhcu{Enter}");
    await expect(tagNames(canvasElement)).toEqual(["Lớp", "Ảnh cũ"]);
    // Alt+arrow reorders a selected tag; Backspace selects first and then removes.
    await userEvent.keyboard("{Escape}{Backspace}{Alt>}{ArrowLeft}{/Alt}");
    await expect(tagNames(canvasElement)).toEqual(["Ảnh cũ", "Lớp"]);
    await expect(canvas.getByText("Đang chọn cột Ảnh cũ")).toBeInTheDocument();
    await userEvent.keyboard("{Backspace}");
    await expect(tagNames(canvasElement)).toEqual(["Lớp"]);
  },
};

export const Dark: Story = {
  args: { value: ["Họ và tên", "Ngày sinh"] },
  globals: dark.globals,
  decorators: [width(420), ...dark.decorators],
};
