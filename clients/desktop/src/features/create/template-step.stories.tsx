import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, userEvent, waitFor, within } from "storybook/test";
import { keptColors } from "@/components/ui/story-setup";
import { StepHost, slide, stepServices } from "./step-story";
import { TemplateStep } from "./template-step";

const some = stepServices();
const vietnamese = stepServices({ language: "vi" });
const many = stepServices({ slides: Array.from({ length: 300 }, (_, index) => slide(index + 1)) });
const empty = stepServices({ slides: [] });

const meta = {
  component: StepHost,
  args: { step: TemplateStep },
  parameters: keptColors,
} satisfies Meta<typeof StepHost>;
export default meta;
type Story = StoryObj<typeof meta>;

export const NoTemplate: Story = {
  args: { template: null },
  decorators: [some.decorator],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.click(await canvas.findByRole("button", { name: "Choose template" }));
    await expect(await canvas.findByRole("group", { name: "Choose a slide of the template" })).toBeVisible();
  },
};

export const ChoosingSlide: Story = {
  decorators: [some.decorator],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    const second = await canvas.findByRole("button", { name: /Slide 2/ });
    await userEvent.click(second);
    await expect(second).toHaveAttribute("aria-pressed", "true");

    const number = canvas.getByRole("spinbutton", { name: "Slide number" });
    await userEvent.clear(number);
    await userEvent.type(number, "9");
    await expect(canvas.getByRole("alert")).toHaveTextContent("Enter a number from 1 to 3.");
    await userEvent.clear(number);
    await userEvent.type(number, "3{Enter}");
    await expect(canvas.getByRole("button", { name: /Slide 3/ })).toHaveAttribute("aria-pressed", "true");
  },
};

export const Preview: Story = {
  decorators: [some.decorator],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.click(await canvas.findByRole("button", { name: "Preview" }));
    const dialog = within(await canvas.findByRole("dialog", { name: "Preview" }));
    await expect(dialog.getByRole("button", { name: "In use" })).toBeDisabled();

    await userEvent.click(dialog.getByRole("button", { name: "Next slide" }));
    await userEvent.click(dialog.getByRole("button", { name: "Use as template" }));
    await expect(dialog.getByRole("button", { name: "In use" })).toBeDisabled();

    const chip = dialog.getByRole("button", { name: "Logo" });
    await userEvent.click(chip);
    await expect(chip).toHaveAttribute("aria-pressed", "true");
    await userEvent.click(dialog.getByRole("button", { name: "Zoom in" }));
    await expect(dialog.getByTitle("Fit to the frame (0)")).toHaveTextContent("125%");
  },
};

/** Only the thumbnails in view ask for their pictures. */
export const ThreeHundredSlides: Story = {
  decorators: [many.decorator],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await canvas.findByRole("button", { name: /Slide 300/ });
    await waitFor(() => expect(many.previews).toContain(1));
    await expect(many.previews.length).toBeLessThan(40);
  },
};

export const NoSlides: Story = {
  decorators: [empty.decorator],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await expect(await canvas.findByRole("alert")).toHaveTextContent("This template has no slides.");
    await expect(canvas.getByRole("button", { name: "Try again" })).toBeVisible();
  },
};

export const Vietnamese: Story = {
  decorators: [vietnamese.decorator],
  play: async ({ canvasElement }) => {
    await expect(await within(canvasElement).findByText("Chọn slide làm mẫu")).toBeVisible();
  },
};
