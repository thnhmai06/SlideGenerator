import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fireEvent, userEvent, waitFor, within } from "storybook/test";
import { keptColors } from "@/components/ui/story-setup";
import type { Book } from "./draft";
import { DEFAULT_CROPS } from "./draft";
import { PictureStep } from "./picture-step";
import { StepHost, stepServices } from "./step-story";

const some = stepServices();
const vietnamese = stepServices({ language: "vi" });

const ruled = (book: Book): Book => ({
  ...book,
  images: [{ shape: "Khung ảnh", columns: ["Ảnh"], crops: DEFAULT_CROPS, fallback: "" }],
});
const lost = (book: Book): Book => ({
  ...book,
  images: [{ shape: "Cũ", columns: ["Ảnh"], crops: DEFAULT_CROPS, fallback: "", gone: true }],
});

const names = (canvasElement: HTMLElement) =>
  [...canvasElement.querySelectorAll(".kit-roi__name")].map((name) => name.textContent);

const meta = {
  component: StepHost,
  args: { step: PictureStep },
  parameters: keptColors,
} satisfies Meta<typeof StepHost>;
export default meta;
type Story = StoryObj<typeof meta>;

const chip = (canvas: ReturnType<typeof within>, name: string) => canvas.findByRole("button", { name });

export const NewRule: Story = {
  decorators: [some.decorator],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.click(await chip(canvas, "Khung ảnh"));
    await expect(canvas.queryByText("Crop methods")).toBeNull();
    await userEvent.type(canvas.getByRole("combobox", { name: "Picture columns for Khung ảnh" }), "Ảnh{Enter}");
    await expect(await canvas.findByText("Crop methods")).toBeVisible();

    await userEvent.click(canvas.getByRole("button", { name: "Choose picture" }));
    await expect(canvas.getByRole("textbox", { name: "Alternative picture path for Khung ảnh" })).toHaveValue(
      "/home/user/khung.png",
    );
    await userEvent.click(canvas.getByRole("button", { name: "Clear all" }));
    await expect(canvas.queryByText("Crop methods")).toBeNull();
  },
};

/** Each click on the spot two shapes share goes one deeper, then none, then the top again. */
export const Overlap: Story = {
  decorators: [some.decorator],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await chip(canvas, "Logo");
    const stage = canvasElement.querySelector(".kit-slide") as HTMLElement;
    const box = stage.getBoundingClientRect();
    const at = { clientX: box.x + box.width * (420 / 1280), clientY: box.y + box.height * (180 / 720), detail: 1 };
    const chosen = () => canvasElement.querySelector(".sg-chip[aria-pressed=true]")?.getAttribute("title") ?? null;
    for (const name of ["Logo", "Khung ảnh", null, "Logo"]) {
      await fireEvent.click(stage, at);
      await expect(chosen()).toBe(name);
    }
  },
};

export const Crops: Story = {
  args: { arrange: ruled },
  decorators: [some.decorator],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.click(await chip(canvas, "Set up: Khung ảnh"));
    const eyes = "Anchor point · Face · Between the eyes";
    const face = "Anchor point · Face · Whole face";
    const detail = "Region · Entropy";
    await expect(names(canvasElement)).toEqual([eyes, face, detail]);

    const first = canvas.getByRole("button", { name: /Between the eyes/ });
    first.focus();
    await userEvent.keyboard("{Alt>}{ArrowDown}{/Alt}");
    await expect(names(canvasElement)).toEqual([face, eyes, detail]);
    await waitFor(() => expect(canvas.getByRole("button", { name: /Between the eyes/ })).toHaveFocus());

    // By pointer: the first row is pulled below the last one.
    const heads = () => canvasElement.querySelectorAll<HTMLElement>(".kit-roi__toggle");
    const from = heads()[0].getBoundingClientRect();
    const to = heads()[2].getBoundingClientRect();
    await fireEvent.pointerDown(heads()[0], { button: 0, clientX: from.x + 4, clientY: from.y + 4 });
    await fireEvent.pointerMove(window, { clientX: from.x + 4, clientY: to.bottom + 4 });
    await fireEvent.pointerUp(window);
    await expect(names(canvasElement)).toEqual([eyes, detail, face]);

    await userEvent.click(canvas.getByRole("button", { name: /Between the eyes/ }));
    const pivot = await canvas.findByRole("spinbutton", { name: "Pivot y" });
    await expect(pivot).toHaveValue(0.33);
    canvas.getByRole("application", { name: /Pivot in the frame/ }).focus();
    await userEvent.keyboard("{ArrowDown}");
    await expect(pivot).toHaveValue(0.34);
    await userEvent.click(canvas.getByRole("button", { name: "Reset Pivot" }));
    await expect(pivot).toHaveValue(0.33);
    await userEvent.click(canvas.getByRole("button", { name: "Nose" }));
    await expect(names(canvasElement)[0]).toBe("Anchor point · Face · Nose");

    await userEvent.click(canvas.getAllByRole("button", { name: "Remove crop method" })[0]);
    await expect(names(canvasElement)).toEqual([detail, face]);
    await userEvent.click(canvas.getByRole("button", { name: "Reset" }));
    await expect(names(canvasElement)).toEqual([eyes, face, detail]);
  },
};

export const Gone: Story = {
  args: { arrange: lost },
  decorators: [some.decorator],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.click(await canvas.findByRole("button", { name: "Remove rule: Cũ" }));
    await expect(canvas.queryByText("Cũ")).toBeNull();
    await expect(document.activeElement?.tagName).toBe("BUTTON");
  },
};

export const Moved: Story = {
  args: { arrange: lost },
  decorators: [some.decorator],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.click(await canvas.findByRole("button", { name: "Move to another shape…" }));
    await userEvent.click(await within(document.body).findByRole("option", { name: "Logo" }));
    await expect(canvas.queryByText("Cũ")).toBeNull();
    const logo = canvas.getByRole("button", { name: "Set up: Logo" });
    await expect(logo).toHaveAttribute("aria-pressed", "true");
    await waitFor(() => expect(logo).toHaveFocus());
  },
};

export const Vietnamese: Story = {
  args: { arrange: ruled },
  decorators: [vietnamese.decorator],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.click(await chip(canvas, "Đã thiết lập: Khung ảnh"));
    await expect(canvas.getByText("Cách cắt")).toBeVisible();
  },
};
