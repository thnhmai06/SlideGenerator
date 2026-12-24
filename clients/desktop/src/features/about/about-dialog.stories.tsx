import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, userEvent, waitFor, within } from "storybook/test";
import { dark, keptColors } from "@/components/ui/story-setup";
import type { UpdateState } from "@/daemon/contract";
import { withServices } from "@/services/story-services";
import { AboutDialog } from "./about-dialog";

const MB = 1024 * 1024;
const release = {
  version: "0.10.0",
  date: "2026-12-18T00:00:00Z",
  size: 84 * MB,
  added: ["Read .xlsb and .tsv workbooks."],
  changed: ["Pictures keep their own resolution."],
  deprecated: [],
  removed: [],
  fixed: ["A run stopped at 99% when a picture cell was empty."],
  security: [],
};
const openPage = fn(async () => {});
const app = (update: Partial<UpdateState>, language: "en" | "vi" = "en") =>
  withServices({
    language,
    shell: { openPage },
    replies: {
      "daemon.getInfo": () => ({
        version: "0.9.0",
        releasedAt: "2026-12-12T00:00:00Z",
        folder: "/home/user/.local/share/SlideFiller",
        logPath: "/home/user/.local/share/SlideFiller/Logs/System/now.log",
      }),
      "update.get": () => ({
        revision: 0,
        update: { status: "Idle", lastChecked: null, release: null, downloaded: 0, error: null, ...update },
      }),
    },
  });

const meta = {
  component: AboutDialog,
  args: { onDismiss: fn() },
  decorators: [
    (Story) => (
      <div style={{ position: "relative", width: 900, height: 700 }}>
        <Story />
      </div>
    ),
  ],
  parameters: keptColors,
} satisfies Meta<typeof AboutDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

export const NotPackaged: Story = {
  decorators: [app({})],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await waitFor(() => expect(canvas.getByText("Updates not checked")).toBeVisible(), { timeout: 3000 });
    await userEvent.click(canvas.getByRole("link", { name: "Source code" }));
    await expect(openPage).toHaveBeenCalledWith("https://github.com/thnhmai06/SlideGenerator");
  },
};

export const Available: Story = {
  decorators: [app({ status: "Available", release })],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.click(await canvas.findByRole("button", { name: "What's new" }));
    await waitFor(() => expect(canvas.getByText("Read .xlsb and .tsv workbooks.")).toBeVisible());
  },
};

export const Downloading: Story = { decorators: [app({ status: "Downloading", release, downloaded: 30 * MB })] };

export const RestartRequired: Story = { decorators: [app({ status: "RestartRequired", release })] };

export const CheckFailed: Story = {
  decorators: [app({ status: "Failed", error: { type: "Update.CheckFailed", message: "m" } })],
};

export const VietnameseDark: Story = {
  ...dark,
  decorators: [...dark.decorators, app({ status: "UpToDate", lastChecked: new Date().toISOString() }, "vi")],
};
