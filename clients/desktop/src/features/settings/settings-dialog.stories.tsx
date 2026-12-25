import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, userEvent, waitFor, within } from "storybook/test";
import { dark, keptColors } from "@/components/ui/story-setup";
import type { Settings } from "@/daemon/contract";
import type { Services } from "@/services/services";
import { withServices } from "@/services/story-services";
import { SettingsDialog } from "./settings-dialog";

const settings: Settings = {
  performance: { maxConcurrentWorksheets: 5 },
  network: {
    proxy: { useProxy: true, proxyAddress: "proxy.local:8080", domain: "", username: "lan", password: "secret" },
    retry: { maxRetries: 3, timeout: 30, maxRetryDelay: 16 },
    maxDownloadBytes: 52_428_800,
    maxBytesPerSecond: 0,
  },
  preview: { fallbackFont: "Arial" },
  update: { autoUpdate: true },
};
const replies = {
  "settings.get": () => ({ revision: 0, settings }),
  "settings.getDefaults": () => settings,
};

let services: Services;
const keep = (opened: Services) => {
  services = opened;
};

const meta = {
  component: SettingsDialog,
  args: { theme: { theme: "system", choose: fn() }, onDismiss: fn() },
  decorators: [
    (Story) => (
      <div style={{ position: "relative", width: 1000, height: 640 }}>
        <Story />
      </div>
    ),
  ],
  parameters: keptColors,
} satisfies Meta<typeof SettingsDialog>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Appearance: Story = { decorators: [withServices({ replies })] };

export const WithoutTray: Story = {
  decorators: [withServices({ replies, machine: { tray: false } })],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await expect(await canvas.findByRole("switch", { name: "Close to tray" })).toBeDisabled();
    await waitFor(() => expect(canvas.getByText(/shows no tray/)).toBeVisible());
  },
};

export const OnMacOS: Story = {
  decorators: [withServices({ replies, machine: { os: "macos" } })],
  play: async ({ canvasElement }) => {
    await expect(await within(canvasElement).findByRole("switch", { name: "Close to Dock" })).toBeEnabled();
  },
};

export const Network: Story = {
  decorators: [withServices({ replies, prepare: keep })],
  play: async ({ canvasElement, args }) => {
    const canvas = within(canvasElement);
    await userEvent.click(await canvas.findByRole("button", { name: "Network" }));
    const retries = await canvas.findByLabelText("Number of retries");
    await userEvent.clear(retries);
    await userEvent.type(retries, "7");
    await expect(retries).toHaveValue(7);
    // Another window saves something: the draft stays.
    const now = services.mirror.getState().settings as Settings;
    services.mirror.setState({ settings: { ...now, preview: { fallbackFont: "Inter" } } });
    await waitFor(() => expect(canvas.getByText(/changed elsewhere/)).toBeVisible());
    await expect(retries).toHaveValue(7);
    await userEvent.click(canvas.getByRole("button", { name: "Close" }));
    await waitFor(() => expect(canvas.getByRole("dialog", { name: "Save your changes?" })).toBeVisible());
    await waitFor(() => expect(canvas.getByText("You have 1 unsaved change.")).toBeVisible());
    await expect(args.onDismiss).not.toHaveBeenCalled();
  },
};

export const Diagnostics: Story = {
  decorators: [withServices({ replies })],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.click(await canvas.findByRole("button", { name: "Diagnostics" }));
    await waitFor(() => expect(canvas.getByRole("log")).toBeVisible());
  },
};

export const NotConnectedYet: Story = {
  decorators: [withServices()],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.click(await canvas.findByRole("button", { name: "Performance" }));
    await waitFor(() => expect(canvas.getByRole("status", { name: "Loading" })).toBeVisible());
  },
};

export const VietnameseDark: Story = {
  ...dark,
  decorators: [...dark.decorators, withServices({ language: "vi", replies })],
};
