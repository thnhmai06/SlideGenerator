import type { Meta, StoryObj } from "@storybook/react-vite";
import { useEffect } from "react";
import { expect, userEvent, waitFor, within } from "storybook/test";
import { useStore } from "zustand";
import { keptColors } from "@/components/ui/story-setup";
import type { LogLine, Run } from "@/daemon/contract";
import { useMirror } from "@/services/services";
import { withServices } from "@/services/story-services";
import { LogBox } from "./log-box";
import { sheetsOf } from "./runs";
import { useRunsView } from "./runs-view";
import { SheetRows } from "./sheet-rows";

const ROWS = 3000;
const at = "2026-12-24T09:15:00Z";
const run: Run = {
  name: "R",
  status: "Running",
  order: 1,
  created: at,
  finished: null,
  saveFolder: "/s",
  logPath: "/log",
  warnings: 1,
  workbooks: [
    {
      name: "Grades.xlsx",
      path: "/d/Grades.xlsx",
      status: "Running",
      warnings: 1,
      worksheets: [
        {
          name: "Class A",
          source: "Class A",
          presentation: "/s/Class A.pptx",
          status: "Running",
          order: 1,
          current: ROWS,
          total: ROWS + 100,
          warnings: 1,
          finished: null,
          error: null,
        },
      ],
    },
  ],
};

function makeLog(): string {
  let number = 0;
  const line = (row: number | null, level: LogLine["level"], content: LogLine["content"], attempt = 1) =>
    JSON.stringify({
      number: ++number,
      timestamp: at,
      level,
      attempt,
      message: "m",
      error: null,
      at: { run: "R", workbook: "Grades.xlsx", worksheet: "Class A", row },
      content,
    });
  const lines = [
    line(null, "Information", { type: "Worksheet.Started" }),
    line(null, "Error", { type: "Workbook.Locked", message: "m", path: "/d/Grades.xlsx" }),
    line(null, "Information", { type: "Worksheet.Resumed" }, 2),
    line(null, "Information", { type: "Worksheet.Read", rows: ROWS + 100 }, 2),
    line(null, "Warning", { type: "Worksheet.SlideLinksRemoved" }, 2),
  ];
  for (let row = 1; row <= ROWS; row++) {
    lines.push(
      line(
        row,
        "Information",
        { type: "Row.TextsFilled", texts: [{ placeholder: "Name", column: "Name", skipped: [] }] },
        2,
      ),
    );
    lines.push(line(row, "Information", { type: "Row.Done", slide: row }, 2));
  }
  return `${lines.join("\n")}\n`;
}

function Host() {
  const view = useRunsView();
  const sheet = useMirror(({ runs }) => runs && sheetsOf(runs[0])[0]);
  const lines = useStore(view.logs.store, ({ logs }) => (sheet && logs.R?.sheets[sheet.key]?.own) ?? null);
  useEffect(() => view.logs.watch("R"), [view]);
  if (!sheet || !lines) return null;
  return (
    <div className="kit" style={{ width: 900 }}>
      <LogBox id={sheet.key} lines={lines} name={sheet.name} live rows={10} compact />
      <SheetRows sheet={sheet} />
    </div>
  );
}

const log = makeLog();
const meta = {
  component: Host,
  parameters: keptColors,
  decorators: [
    withServices({
      replies: { "run.list": () => ({ revision: 0, runs: [run] }) },
      files: { readLog: async (_, from) => ({ text: log.slice(from), end: log.length }) },
    }),
  ],
} satisfies Meta<typeof Host>;
export default meta;
type Story = StoryObj<typeof meta>;

export const LogOpensAndSteps: Story = {
  play: async ({ canvas }) => {
    const open = await canvas.findByRole("button", { name: "Click to expand the log of Class A" });
    await expect(canvas.queryByRole("log")).toBeNull();
    await userEvent.click(open);
    const box = await canvas.findByRole("log", { name: "Log of Class A" });
    await expect(canvas.getByRole("button", { name: "Collapse the log of Class A" })).toHaveFocus();
    await expect(within(box).getByText("Error: Grades.xlsx is open in another program").parentElement).toHaveClass(
      "is-old",
    );
    await expect(canvas.queryByRole("button", { name: /01 error/ }), "it was given up").toBeNull();

    await userEvent.click(canvas.getByRole("button", { name: "Go to 01 warning in the log" }));
    const line = within(box).getByText("Removed the links to other slides in the template").parentElement;
    await waitFor(() => expect(line).toHaveClass("is-at"));
  },
};

export const RowsStayFewAndCanBeReached: Story = {
  play: async ({ canvas, canvasElement }) => {
    await canvas.findByRole("list", { name: "Rows of Class A" });
    await expect(canvasElement.querySelectorAll("[data-logrow]").length).toBeLessThan(30);
    await expect(await canvas.findByRole("button", { name: "Row 3,000" }), "it follows the end").toBeVisible();

    await userEvent.type(canvas.getByRole("textbox", { name: "Go to a row of Class A" }), "1234{Enter}");
    const row = await canvas.findByRole("button", { name: "Row 1,234" });
    await waitFor(() => expect(row).toHaveFocus());
    await expect(row).toHaveAttribute("aria-expanded", "true");
    await expect(canvas.getByText("Created slide 1,234")).toBeVisible();

    await userEvent.type(canvas.getByRole("textbox", { name: "Go to a row of Class A" }), "{Control>}a{/Control}3050");
    await expect(await canvas.findByText("Row 3,050 has not been created yet.")).toBeVisible();
  },
};
