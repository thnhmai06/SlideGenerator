import type { SidebarsConfig } from "@docusaurus/plugin-content-docs";

export default {
  guide: [
    "index",
    "install",
    "first-run",
    {
      type: "category",
      label: "Run setup",
      collapsed: false,
      items: ["workbooks", "templates", "placeholders", "pictures", "output"],
    },
    { type: "category", label: "Progress and results", collapsed: false, items: ["progress", "results"] },
    { type: "category", label: "The app", collapsed: false, items: ["settings", "updates"] },
    { type: "category", label: "Help", collapsed: false, items: ["errors", "log", "faq"] },
  ],
} satisfies SidebarsConfig;
