import type { Meta, StoryObj } from "@storybook/react-vite";
import { useState } from "react";
import { expect, fn, userEvent, within } from "storybook/test";
import { keptColors } from "@/components/ui/story-setup";
import { withServices } from "@/services/story-services";
import { PathField, type PathFieldProps } from "./path-field";

function Controlled({ path, onSettle, ...props }: PathFieldProps) {
  const [value, setValue] = useState(path);
  return (
    <PathField
      {...props}
      path={value}
      onSettle={(next) => {
        onSettle(next);
        setValue(next);
      }}
    />
  );
}

const meta = {
  component: PathField,
  parameters: keptColors,
  args: { path: "/data/A.xlsx", kind: "workbook", label: "Workbook file path", onSettle: fn(), onPick: fn() },
  render: (args) => <Controlled {...args} />,
  decorators: [
    (Story) => (
      <div className="kit-pathrow" style={{ width: 560 }}>
        <Story />
      </div>
    ),
    withServices(),
  ],
} satisfies Meta<typeof PathField>;
export default meta;
type Story = StoryObj<typeof meta>;

export const File: Story = {
  play: async ({ canvasElement, args }) => {
    const field = await within(canvasElement).findByRole("textbox", { name: "Workbook file path" });
    await userEvent.clear(field);
    await userEvent.type(field, '"/data/B.txt"{Enter}');
    await expect(within(canvasElement).getByRole("alert")).toHaveTextContent("Only .xls, .xlsx");
    await expect(args.onSettle).not.toHaveBeenCalled();
    await userEvent.type(field, "{Escape}");
    await expect(field).toHaveValue("/data/A.xlsx");
    await userEvent.clear(field);
    await userEvent.type(field, "/data/B.xlsx{Enter}");
    await expect(args.onSettle).toHaveBeenCalledWith("/data/B.xlsx");
  },
};

export const Folder: Story = {
  args: { path: "/data", kind: "folder", label: "Save folder" },
  play: async ({ canvasElement }) => {
    const field = await within(canvasElement).findByRole("textbox", { name: "Save folder" });
    await userEvent.clear(field);
    await expect(within(canvasElement).getByRole("alert")).toHaveTextContent("Choose a save folder.");
    await userEvent.type(field, "slides");
    await expect(within(canvasElement).getByRole("alert")).toHaveTextContent("A full path is needed");
  },
};
