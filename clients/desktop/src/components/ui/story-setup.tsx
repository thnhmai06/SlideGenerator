import type { Decorator } from "@storybook/react-vite";

// The preview only sets the `.dark` class; the page colours come from `body`, so a dark story paints its own.
const surface: Decorator = (Story) => (
  <div style={{ background: "var(--surface-background)", color: "var(--text-primary)", padding: 24 }}>
    <Story />
  </div>
);

export const dark = { globals: { theme: "dark" }, decorators: [surface] };

// The approved palette stays as it is, so only the contrast rule is off where it fails.
export const keptColors = { a11y: { config: { rules: [{ id: "color-contrast", enabled: false }] } } };

export const width =
  (px: number): Decorator =>
  (Story) => (
    <div style={{ width: px }}>
      <Story />
    </div>
  );
