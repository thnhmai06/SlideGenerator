import type { Preview } from "@storybook/react-vite";
import "@/styles/index.css";

const preview: Preview = {
  parameters: { a11y: { test: "error" }, layout: "centered" },
  globalTypes: {
    theme: {
      description: "Theme",
      toolbar: { icon: "contrast", items: ["light", "dark"], dynamicTitle: true },
    },
  },
  initialGlobals: { theme: "light" },
  decorators: [
    (Story, { globals }) => (
      <div className={globals.theme === "dark" ? "dark" : undefined}>
        <Story />
      </div>
    ),
  ],
};

export default preview;
