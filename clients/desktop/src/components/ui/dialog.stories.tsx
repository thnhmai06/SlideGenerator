import type { Meta, StoryObj } from "@storybook/react-vite";
import { useState } from "react";
import { expect, fn, userEvent, within } from "storybook/test";
import { Button } from "@/components/ui/button";
import { Dialog, type DialogProps } from "@/components/ui/dialog";
import { Dropdown } from "@/components/ui/dropdown";
import { Icon } from "@/components/ui/icon";
import { dark, keptColors } from "@/components/ui/story-setup";

function Opener({ onDismiss, ...props }: DialogProps) {
  const [open, setOpen] = useState(false);
  const close = () => {
    setOpen(false);
    onDismiss();
  };
  return (
    <div style={{ position: "relative", width: 720, height: 420 }}>
      <Button onClick={() => setOpen(true)}>Mở hộp thoại</Button>
      {open ? <Dialog {...props} onDismiss={close} /> : null}
    </div>
  );
}

const onTop = fn();

const meta = {
  component: Dialog,
  args: {
    title: "Xem trước",
    closeLabel: "Đóng",
    icon: <Icon name="eye" size={20} />,
    actions: <Button>Đóng lại</Button>,
    children: "Slide 1 trên 12",
    onDismiss: fn(),
  },
  render: (args) => <Opener {...args} />,
} satisfies Meta<typeof Dialog>;
export default meta;
type Story = StoryObj<typeof meta>;

const open = async (canvasElement: HTMLElement) => {
  const canvas = within(canvasElement);
  const opener = canvas.getByRole("button", { name: "Mở hộp thoại" });
  await userEvent.click(opener);
  return { canvas, opener };
};

export const Escape: Story = {
  play: async ({ args, canvasElement }) => {
    const { canvas, opener } = await open(canvasElement);
    await expect(canvas.getByRole("dialog", { name: "Xem trước" })).toHaveFocus();
    await userEvent.keyboard("{Escape}");
    await expect(args.onDismiss).toHaveBeenCalledOnce();
    await expect(canvas.queryByRole("dialog")).toBeNull();
    await expect(opener).toHaveFocus();
  },
};

export const CloseButton: Story = {
  play: async ({ canvasElement }) => {
    const { canvas, opener } = await open(canvasElement);
    await userEvent.click(canvas.getByRole("button", { name: "Đóng" }));
    await expect(opener).toHaveFocus();
  },
};

export const Scrim: Story = {
  play: async ({ args, canvasElement }) => {
    await open(canvasElement);
    await userEvent.click(canvasElement.querySelector(".sg-scrim") as HTMLElement);
    await expect(args.onDismiss).toHaveBeenCalledOnce();
  },
};

export const LongContent: Story = {
  parameters: keptColors,
  args: {
    title: "Mẹo nhập",
    variant: "tips",
    icon: <Icon name="lightbulb" size={20} />,
    actions: undefined,
    bar: <Button variant="primary">Đóng lại</Button>,
    children: Array.from({ length: 40 }, (_, index) => `Mẹo ${index + 1}`).map((tip) => <p key={tip}>{tip}</p>),
  },
  play: async ({ canvasElement }) => {
    const { canvas } = await open(canvasElement);
    const dialog = canvas.getByRole("dialog");
    const body = dialog.querySelector(".sg-dialog__body") as HTMLElement;
    await expect(body.scrollHeight).toBeGreaterThan(body.clientHeight);
    const box = dialog.getBoundingClientRect();
    await expect(canvas.getByRole("heading").getBoundingClientRect().top).toBeGreaterThanOrEqual(box.top);
    await expect(canvas.getByRole("button", { name: "Đóng lại" }).getBoundingClientRect().bottom).toBeLessThanOrEqual(
      box.bottom,
    );
  },
};

export const Dark: Story = {
  ...dark,
  play: async ({ canvasElement }) => {
    await open(canvasElement);
  },
};

export const EscapeClosesTheTopOne: Story = {
  render: (args) => (
    <>
      <Dialog {...args} />
      <Dialog title="Hủy thay đổi?" closeLabel="Đóng hộp trên" onDismiss={onTop}>
        <Dropdown value="" label="Chọn" placeholder="Chọn" options={["Một", "Hai"]} />
      </Dialog>
    </>
  ),
  play: async ({ args, canvasElement }) => {
    onTop.mockClear();
    await userEvent.click(within(canvasElement).getByRole("button", { name: "Chọn" }));
    await userEvent.keyboard("{Escape}");
    await expect(within(canvasElement).queryByRole("listbox")).toBeNull();
    await expect(onTop).not.toHaveBeenCalled();

    await userEvent.keyboard("{Escape}");
    await expect(onTop).toHaveBeenCalledOnce();
    await expect(args.onDismiss).not.toHaveBeenCalled();
  },
};
