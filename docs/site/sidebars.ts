import type { SidebarsConfig } from "@docusaurus/plugin-content-docs";

export default {
  guide: [
    "index",
    "install",
    "first-run",
    {
      type: "category",
      label: "Preparation",
      collapsed: false,
      items: ["prepare-workbook", "prepare-template"],
    },
    {
      type: "category",
      label: "New",
      collapsed: false,
      items: ["run", "workbooks", "templates", "placeholders", "pictures", "output", "start"],
    },
    {
      type: "category",
      label: "Progress",
      collapsed: false,
      link: { type: "doc", id: "progress" },
      items: ["controls", "log"],
    },
    "results",
    { type: "category", label: "The app", collapsed: false, items: ["settings", "updates"] },
    { type: "category", label: "Help", collapsed: false, items: ["errors", "faq"] },
  ],
} satisfies SidebarsConfig;
