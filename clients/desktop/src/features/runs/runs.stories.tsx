import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fireEvent, fn, userEvent, waitFor, within } from "storybook/test";
import { keptColors, width } from "@/components/ui/story-setup";
import type { LogLine, Run, Status, Worksheet } from "@/daemon/contract";
import { withServices } from "@/services/story-services";
import { ProgressScreen } from "./progress-screen";
import { ResultsScreen } from "./results-screen";

const at = "2026-12-24T09:15:00Z";
const sheet = (name: string, status: Status, over: Partial<Worksheet> = {}): Worksheet => ({
  name,
  source: name,
  presentation: `/out/Grades/${name}.pptx`,
  status,
  order: status === "Complete" || status === "Cancelled" ? null : 1,
  current: status === "Complete" ? 32 : 9,
  total: 32,
  warnings: 0,
  finished: null,
  error: null,
  ...over,
});
const run = (name: string, order: number, sheets: Worksheet[], over: Partial<Run> = {}): Run => ({
  name,
  status: sheets[0].status,
  order,
  created: at,
  finished: null,
  saveFolder: "/out",
  logPath: "/log",
  warnings: 0,
  workbooks: [
    { name: "Grades.xlsx", path: "/data/Grades.xlsx", status: sheets[0].status, warnings: 0, worksheets: sheets },
  ],
  ...over,
});

const going = [
  run("Term 2", 1, [sheet("Class A", "Running"), sheet("Class B", "Pending", { order: 2 })]),
  run("Term 1", 2, [sheet("Class C", "Paused")]),
];
const locked = { type: "Workbook.Locked", message: "m", path: "/data/Grades.xlsx" } as const;
const ended = [
  run("Finished", 1, [sheet("Class D", "Complete")], { finished: new Date().toISOString() }),
  run("Broken", 2, [sheet("Class E", "Failed", { error: locked })], { finished: at }),
];

/** A daemon with these runs, and what it was asked. */
function daemon(runs: Run[], readLog = "") {
  const asked = fn().mockName("asked");
  const note = (message: string) => (body: unknown) => {
    asked(message, body);
  };
  const messages = ["run.worksheet.pause", "run.worksheet.stop", "run.worksheet.reorder", "run.reorder", "run.delete"];
  return {
    asked,
    decorator: withServices({
      replies: {
        "run.list": () => ({ revision: 0, runs }),
        ...Object.fromEntries(messages.map((message) => [message, note(message)])),
      },
      files: { readLog: async (_, from) => ({ text: readLog.slice(from), end: readLog.length }) },
    }),
  };
}

const meta = {
  component: ProgressScreen,
  parameters: { ...keptColors, layout: "fullscreen" },
  decorators: [width(1100)],
} satisfies Meta<typeof ProgressScreen>;
export default meta;
type Story = StoryObj<typeof meta>;

const progress = daemon(going);
export const PausesAndStops: Story = {
  decorators: [progress.decorator],
  play: async ({ canvas }) => {
    await expect(await canvas.findByText("01 running · 02 runs")).toBeVisible();
    await userEvent.click(canvas.getByRole("button", { name: "Term 2" }));
    await userEvent.click(await canvas.findByRole("button", { name: "Grades.xlsx" }));
    const first = await canvas.findByRole("button", { name: "Class A" });
    await waitFor(() => expect(first).toBeVisible());

    await userEvent.click(canvas.getByRole("button", { name: "Pause worksheet Class A" }));
    await expect(progress.asked).toHaveBeenCalledWith("run.worksheet.pause", {
      worksheets: [{ run: "Term 2", workbook: "Grades.xlsx", worksheet: "Class A" }],
    });
    await expect(canvas.getByRole("button", { name: "Pause worksheet Class A" })).toHaveAttribute("aria-disabled");
    await expect(canvas.getByText("Pausing…")).toBeVisible();

    await userEvent.click(canvas.getByRole("button", { name: "Stop worksheet Class B" }));
    const dialog = await within(document.body).findByRole("dialog", { name: "Stop 01 worksheet?" });
    await userEvent.click(within(dialog).getByRole("button", { name: "Stop" }));
    await expect(progress.asked).toHaveBeenCalledWith("run.worksheet.stop", {
      worksheets: [{ run: "Term 2", workbook: "Grades.xlsx", worksheet: "Class B" }],
    });
  },
};

const chosen = daemon(going);
export const ChoosesAll: Story = {
  decorators: [chosen.decorator],
  play: async ({ canvas }) => {
    await canvas.findByRole("button", { name: "Term 2" });
    await userEvent.keyboard("{Control>}a{/Control}");
    await expect(canvas.getByText("02 runs, 03 worksheets chosen")).toBeVisible();
    await expect(canvas.getByRole("button", { name: "Stop (03)" })).toBeVisible();
    await userEvent.click(canvas.getAllByRole("checkbox", { name: "Choose the run", checked: true })[0]);
    await userEvent.keyboard("{Escape}");
    await expect(canvas.getByRole("button", { name: "Stop all" })).toBeVisible();
  },
};

const found = daemon(going);
export const SearchesAndFilters: Story = {
  decorators: [found.decorator],
  play: async ({ canvas }) => {
    const search = await canvas.findByRole("searchbox");
    await userEvent.type(search, "Class C");
    await expect(await canvas.findByText("Found 01 run")).toBeVisible();
    await userEvent.type(search, "zzz");
    await expect(await canvas.findByText("No runs match")).toBeVisible();
    await userEvent.click(canvas.getByRole("button", { name: "Clear the search and filter" }));

    await userEvent.click(canvas.getByRole("button", { name: "Status" }));
    await userEvent.click(canvas.getByRole("checkbox", { name: "Paused" }));
    await expect(await canvas.findByText("Found 01 run")).toBeVisible();
    await userEvent.keyboard("{Escape}");
    await expect(canvas.getByRole("button", { name: "Status: 01" })).toHaveFocus();
  },
};

const order = daemon(going);
export const MovesWithTheKeyboard: Story = {
  decorators: [order.decorator],
  play: async ({ canvas }) => {
    const first = await canvas.findByRole("button", { name: "Term 2" });
    first.focus();
    await userEvent.keyboard("{Alt>}{ArrowDown}{/Alt}");
    await expect(order.asked).toHaveBeenCalledWith("run.reorder", { runs: ["Term 2"], before: null });
    // Out of sight until the pointer goes to its side of the row.
    canvas.getByLabelText("Move the run Term 1 to the top").click();
    await expect(order.asked).toHaveBeenCalledWith("run.reorder", { runs: ["Term 1"], before: "Term 2" });
  },
};

const line = (number: number): LogLine => ({
  number,
  timestamp: at,
  level: "Warning",
  attempt: 1,
  message: "m",
  error: null,
  at: { run: "Term 1", workbook: "Grades.xlsx", worksheet: "Class C", row: null },
  content: { type: "Worksheet.SlideLinksRemoved" },
});
const warned = daemon(
  [run("Term 1", 1, [sheet("Class C", "Paused", { warnings: 1 })], { warnings: 1 })],
  `${JSON.stringify(line(1))}\n`,
);
export const JumpsToAWarningOfAClosedRun: Story = {
  decorators: [warned.decorator],
  play: async ({ canvas }) => {
    await userEvent.click(await canvas.findByRole("button", { name: "Go to 01 warning" }));
    const worksheet = await canvas.findByRole("button", { name: "Class C" });
    await expect(worksheet).toHaveAttribute("aria-expanded", "true");
    await waitFor(() => expect(worksheet).toHaveFocus());
  },
};

const results = daemon(ended);
export const DeletesAResult: Story = {
  decorators: [results.decorator],
  render: () => <ResultsScreen />,
  play: async ({ canvas }) => {
    await expect(await canvas.findByRole("heading", { name: "Today" })).toBeVisible();
    await expect(canvas.getByText("Grades.xlsx is open in another program")).toBeVisible();
    await expect(canvas.getByRole("button", { name: "Resume the run" })).toBeVisible();

    await userEvent.click(canvas.getAllByRole("button", { name: "Open the folder /out" })[0]);
    await expect(await canvas.findByText(/The folder \/out was not found/)).toBeVisible();

    const [remove] = canvas.getAllByRole("button", { name: "Delete the run from Results" });
    await userEvent.click(remove);
    const dialog = await within(document.body).findByRole("dialog", { name: "Delete 01 worksheet from Results?" });
    await userEvent.click(within(dialog).getByRole("button", { name: "Delete from Results" }));
    await expect(results.asked).toHaveBeenCalledWith("run.delete", { runs: ["Finished"] });
    await expect(canvas.getByText("Deleting…")).toBeVisible();
  },
};

export const NothingUnderWay: Story = {
  decorators: [daemon([]).decorator],
  play: async ({ canvas }) => {
    await expect(await canvas.findByText("No runs under way")).toBeVisible();
  },
};

export const NoResults: Story = {
  decorators: [daemon([]).decorator],
  render: () => <ResultsScreen />,
  play: async ({ canvas }) => {
    await expect(await canvas.findByText("No results yet")).toBeVisible();
  },
};

const dragged = daemon(going);
export const MovesByDragging: Story = {
  decorators: [dragged.decorator],
  play: async ({ canvas }) => {
    const first = await canvas.findByRole("button", { name: "Term 2" });
    const second = canvas.getByRole("button", { name: "Term 1" }).getBoundingClientRect();
    const from = first.getBoundingClientRect();
    await fireEvent.pointerDown(first, { button: 0, clientX: from.x + 5, clientY: from.y + 5 });
    await fireEvent.pointerMove(window, { clientX: from.x + 5, clientY: second.bottom + 20 });
    await fireEvent.pointerUp(window);
    await expect(dragged.asked).toHaveBeenCalledWith("run.reorder", { runs: ["Term 2"], before: null });
    await expect(first).toHaveAttribute("aria-expanded", "false");
  },
};

const many = daemon([
  run(
    "Term 3",
    1,
    Array.from({ length: 300 }, (_, index) =>
      index === 249
        ? sheet("Class 250", "Failed", { error: locked, order: 250 })
        : sheet(`Class ${index + 1}`, "Paused", { order: index + 1 }),
    ),
  ),
]);
export const DrawsWorksheetsAsTheyComeNear: Story = {
  decorators: [many.decorator],
  play: async ({ canvas, canvasElement }) => {
    await userEvent.click(await canvas.findByRole("button", { name: "Term 3" }));
    await userEvent.click(await canvas.findByRole("button", { name: "Grades.xlsx" }));
    await waitFor(() => expect(canvas.getByRole("button", { name: "Class 1" })).toBeVisible());
    const rows = canvasElement.querySelectorAll<HTMLElement>("[data-sheet]");
    await expect(rows).toHaveLength(300);
    // What has ended comes last, so the failed one is out of sight.
    const failed = () => canvas.queryByRole("button", { name: "Class 250" });
    await expect(failed()).toBeNull();
    // An empty row is as high as a drawn one, so nothing moves when it is drawn.
    await expect(rows[299].offsetHeight).toBe(rows[0].offsetHeight);

    await userEvent.click(canvas.getAllByRole("button", { name: "Go to the error" })[0]);
    await waitFor(() => expect(failed()).toBeVisible());
    await waitFor(() => expect(document.activeElement?.closest("[data-sheet]")).toContainElement(failed()));
    await expect(canvas.queryByRole("button", { name: "Class 150" })).toBeNull();

    const list = rows[0].parentElement as HTMLElement;
    list.scrollTop = list.scrollHeight / 2;
    await expect(await canvas.findByRole("button", { name: "Class 150" })).toBeVisible();

    await userEvent.type(canvas.getByRole("searchbox"), "Class 15");
    await waitFor(() => expect(canvas.getByRole("button", { name: "Class 159" })).toBeVisible());
  },
};

const far = daemon([
  run(
    "Term 3",
    1,
    Array.from({ length: 300 }, (_, index) => sheet(`Class ${index + 1}`, "Paused", { order: index + 1 })),
  ),
]);
export const DragsPastWorksheetsNotDrawnYet: Story = {
  decorators: [far.decorator],
  play: async ({ canvas, canvasElement }) => {
    await userEvent.click(await canvas.findByRole("button", { name: "Term 3" }));
    await userEvent.click(await canvas.findByRole("button", { name: "Grades.xlsx" }));
    const first = await canvas.findByRole("button", { name: "Class 1" });
    const list = canvasElement.querySelector("[data-sheet]")?.parentElement as HTMLElement;
    await waitFor(() => expect(list.clientHeight).toBeLessThan(600));
    await waitFor(() => expect(first).toBeVisible());
    const from = first.getBoundingClientRect();
    await fireEvent.pointerDown(first, { button: 0, clientX: from.x + 5, clientY: from.y + 5 });
    // Far below the list, which can still be rolling open, so that it scrolls at full speed.
    await fireEvent.pointerMove(window, { clientX: from.x + 5, clientY: window.innerHeight });
    await waitFor(() => expect(list.scrollTop).toBeGreaterThan(2500), { timeout: 10_000 });
    await fireEvent.pointerUp(window);
    // This daemon moves nothing, so what it was asked last tells how far the row came.
    const [message, move] = far.asked.mock.lastCall ?? [];
    await expect(message).toBe("run.worksheet.reorder");
    await expect(move.worksheets).toEqual([{ workbook: "Grades.xlsx", worksheet: "Class 1" }]);
    await expect(Number(move.before.worksheet.slice("Class ".length))).toBeGreaterThan(50);
  },
};
