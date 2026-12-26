import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, waitFor, within } from "storybook/test";
import { dark, keptColors } from "@/components/ui/story-setup";
import type { Book } from "./draft";
import { StepHost, slide, stepServices } from "./step-story";
import { TextStep } from "./text-step";

const some = stepServices();
const many = stepServices({
  slides: [slide(1, { placeholders: Array.from({ length: 40 }, (_, index) => `P${index + 1}`) })],
});

/** The saved template lost a placeholder that had a column. */
const lost = (book: Book): Book => ({
  ...book,
  texts: [...book.texts, { placeholder: "Cũ", columns: ["Lớp"], gone: true }],
});

const meta = {
  component: StepHost,
  args: { step: TextStep },
  parameters: keptColors,
} satisfies Meta<typeof StepHost>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Rules: Story = {
  decorators: [some.decorator],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    const input = await canvas.findByRole("combobox", { name: "Columns filling Họ tên" });
    await expect(canvas.getAllByText("No column is assigned to this placeholder.")).toHaveLength(2);
    await userEvent.type(input, "Họ tên{Enter}");
    await waitFor(() => expect(canvas.getAllByText("No column is assigned to this placeholder.")).toHaveLength(1));

    await userEvent.click(canvas.getByRole("checkbox", { name: "Replace in notes too" }));
    await expect(await canvas.findByText("In the notes")).toBeVisible();

    await userEvent.click(canvas.getByRole("button", { name: "Typing tips" }));
    const tips = within(await canvas.findByRole("dialog", { name: "Typing tips" }));
    await userEvent.click(tips.getAllByRole("button", { name: "Close" })[0]);
  },
};

export const Gone: Story = {
  args: { arrange: lost },
  decorators: [some.decorator],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.click(await canvas.findByRole("button", { name: "Remove rule: Cũ" }));
    await waitFor(() => expect(canvas.queryByText("Cũ")).toBeNull());
    await expect(canvasElement.contains(document.activeElement)).toBe(true);
    await expect(document.activeElement?.tagName).not.toBe("BODY");
  },
};

export const Many: Story = {
  decorators: [many.decorator],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    const search = await canvas.findByRole("searchbox", { name: "Find a placeholder" });
    await userEvent.type(search, "zzz");
    await expect(await canvas.findByText("No matching placeholders.")).toBeVisible();
  },
};

export const NoTemplate: Story = {
  args: { template: null },
  decorators: [some.decorator],
};

export const Dark: Story = { ...dark, args: { arrange: lost }, decorators: [some.decorator, ...dark.decorators] };
