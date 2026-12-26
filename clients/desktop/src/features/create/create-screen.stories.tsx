import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect, fn, userEvent, waitFor, within } from "storybook/test";
import { keptColors } from "@/components/ui/story-setup";
import { ProblemError } from "@/daemon/client";
import type { GenerationRequest, Problem } from "@/daemon/contract";
import type { DropListener } from "@/platform/platform";
import type { Services } from "@/services/services";
import { withServices } from "@/services/story-services";
import { CreateScreen } from "./create-screen";
import { type Draft, emptyDraft } from "./draft";

const sheets = (count: number) =>
  Array.from({ length: count }, (_, i) => ({ name: `Class ${i + 1}`, rows: 32, headers: ["Name", "Photo"] }));

const slide = { slide: 1, width: 960, height: 540, placeholders: ["name"], notePlaceholders: [], shapes: [] };

/** A workbook as an earlier session left it, with a template and one rule. */
const kept = (path: string): Draft["books"][number] => ({
  id: path,
  path,
  separator: "",
  reading: true,
  problem: null,
  modified: null,
  sheets: [],
  template: { path: "/data/T.pptx", slide: 1, file: null },
  texts: [{ placeholder: "name", columns: ["Name"] }],
  images: [],
  spare: { texts: [], images: [] },
  fillNotes: false,
});

/** Sets up what the app kept from before. */
const remember = (...paths: string[]) =>
  localStorage.setItem(
    "create-draft",
    JSON.stringify({ ...emptyDraft(), saveFolder: "/home/user/Slides", books: paths.map(kept) }),
  );

const answers = {
  "document.workbook.summarize": () => ({ sheets: sheets(2) }),
  "document.template.summarize": () => ({ slides: [slide] }),
  "document.workbook.previewRows": () => ({ total: 32, rows: [{ row: 1, values: ["An", "a.png"] }] }),
  "generation.compile": ({ recipe }: GenerationRequest) => ({
    problems: [],
    worksheets: recipe.mappings.flatMap(({ sources }) =>
      sources.map(({ workbook, worksheet }) => ({
        workbook: workbook.path,
        worksheet,
        presentation: `/home/user/Slides/${worksheet}.pptx`,
        rows: 32,
        problems: [],
        warnings: [{ type: "Presentation.WillOverwrite", path: `/home/user/Slides/${worksheet}.pptx`, message: "m" }],
      })),
    ),
  }),
  "generation.run": fn(() => ({ run: "A" })),
};

const picked = [["/data/A.xlsx", "/data/B.xlsx"], ["/data/A.xlsx"]];
const reveal = fn(async () => {});
let dropped: DropListener;
let app: Services;

const meta = {
  component: CreateScreen,
  parameters: { ...keptColors, layout: "fullscreen" },
  beforeEach: () => localStorage.removeItem("create-draft"),
  decorators: [
    (Story) => (
      <div className="kit" style={{ height: "100vh", overflow: "auto" }}>
        <Story />
      </div>
    ),
  ],
} satisfies Meta<typeof CreateScreen>;
export default meta;
type Story = StoryObj<typeof meta>;

export const Loading: Story = {
  decorators: [withServices({ replies: { "run.list": () => undefined } })],
};

export const AddAndSetUp: Story = {
  decorators: [
    withServices({
      replies: answers,
      files: {
        pick: async () => picked.shift() ?? [],
        reveal,
        onDrop: (listener) => {
          dropped = listener;
          return () => {};
        },
      },
    }),
  ],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await waitFor(() => expect(canvas.getByText("No workbook yet.")).toBeVisible());
    await userEvent.click(canvas.getByRole("button", { name: "Add workbook" }));
    await waitFor(() => expect(canvas.getByText("Workbooks (02):")).toBeVisible());
    // The last one added is open, at its template.
    await waitFor(() => expect(canvas.getByRole("button", { name: /Data/ })).toBeVisible());

    dropped.dropped(["/data/A.xlsx", "/data/notes.txt"]);
    await waitFor(() => expect(canvas.getByText(/Skipped 1 file that is not a workbook: notes.txt/)).toBeVisible());

    await userEvent.click(canvas.getByRole("button", { name: /Data/ }));
    await expect(await canvas.findByRole("checkbox", { name: "Use worksheet Class 1" })).toBeChecked();
    await userEvent.click(canvas.getAllByRole("radio", { name: "Range" })[0]);
    const to = canvas.getByRole("spinbutton", { name: "To" });
    await userEvent.clear(to);
    await waitFor(() => expect(canvas.getByText("Invalid filter")).toBeVisible());
    await userEvent.type(to, "4");
    await waitFor(() => expect(canvas.getByText("4 slides")).toBeVisible());
    await userEvent.click(canvas.getAllByRole("button", { name: "Preview" })[0]);
    await waitFor(() => expect(canvas.getByRole("cell", { name: "An" })).toBeVisible());

    await userEvent.type(canvas.getByRole("searchbox", { name: "Search worksheets" }), "2");
    await expect(canvas.getByRole("checkbox", { name: "Select all found (1)" })).toBeInTheDocument();

    const path = canvas.getByRole("textbox", { name: "Workbook file path" });
    await userEvent.clear(path);
    await userEvent.type(path, "/data/A.xlsx{Enter}");
    await expect(await canvas.findByText("Workbook A.xlsx is already in the list.")).toBeInTheDocument();
    await userEvent.click(canvas.getByRole("button", { name: "Open folder" }));
    await expect(reveal).toHaveBeenCalledWith("/data/B.xlsx");

    await userEvent.type(canvas.getByRole("searchbox", { name: "Search workbooks" }), "zzz");
    await waitFor(() => expect(canvas.getByText("No workbook matches.")).toBeVisible());
    await userEvent.keyboard("{Escape}");

    await userEvent.click(canvas.getByRole("button", { name: "Remove workbook B.xlsx" }));
    // A filter was chosen, so it asks; Esc keeps it.
    const dialog = within(document.body);
    await expect(await dialog.findByRole("dialog", { name: "Remove workbook?" })).toBeInTheDocument();
    await userEvent.keyboard("{Escape}");
    await userEvent.click(canvas.getByRole("button", { name: "Remove workbook A.xlsx" }));
    await waitFor(() => expect(canvas.getByText("Workbooks (01):")).toBeVisible());
    await waitFor(() => expect(document.activeElement).toHaveTextContent("B.xlsx"));

    await userEvent.click(canvas.getByRole("button", { name: "Clear all" }));
    const asked = await dialog.findByRole("dialog", { name: "Clear all?" });
    await userEvent.click(within(asked).getByRole("button", { name: "Clear all" }));
    await waitFor(() => expect(canvas.getByText("No workbook yet.")).toBeVisible());
  },
};

export const ReadyToRun: Story = {
  decorators: [
    withServices({
      replies: answers,
      prepare: (services) => {
        remember("/data/A.xlsx", "/data/B.xlsx");
        app = services;
      },
    }),
  ],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    const dialog = within(document.body);
    const run = await canvas.findByRole("button", { name: "Run" });
    await waitFor(() => expect(run).toBeEnabled(), { timeout: 3000 });
    await expect(canvas.getByRole("textbox", { name: "Run name" })).toHaveValue("A");

    // The footer leads to the next warning, also to a workbook that a search hides.
    await userEvent.type(canvas.getByRole("searchbox", { name: "Search workbooks" }), "zzz");
    await userEvent.click(await canvas.findByRole("button", { name: /warnings/ }, { timeout: 3000 }));
    await waitFor(() => expect(canvas.getByRole("button", { name: /Presentations to make/ })).toBeVisible());
    await expect(canvas.getByRole("searchbox", { name: "Search workbooks" })).toHaveValue("");
    await userEvent.click(canvas.getByRole("button", { name: /A\.xlsx.*presentation/ }));
    await userEvent.click(canvas.getByRole("button", { name: /Presentations to make/ }));
    await waitFor(() => expect(canvas.getByText("02 presentations to make in this run:")).toBeVisible());

    await userEvent.click(canvas.getAllByRole("button", { name: "Copy to…" })[0]);
    await userEvent.click(await dialog.findByRole("checkbox", { name: "B.xlsx" }));
    await userEvent.click(dialog.getByRole("button", { name: "Copy settings" }));
    await userEvent.click(await dialog.findByRole("button", { name: "Overwrite" }));

    await waitFor(() => expect(run).toBeEnabled(), { timeout: 3000 });
    await userEvent.keyboard("{Control>}{Enter}{/Control}");
    await userEvent.click(await dialog.findByRole("button", { name: "Replace" }));
    await waitFor(() => expect(app.navigation.getState().target).toEqual({ run: "A" }));
    await waitFor(() => expect(canvas.getByText("No workbook yet.")).toBeVisible());
  },
};

/** One file is locked, one is gone. */
export const Unread: Story = {
  decorators: [
    withServices({
      replies: answers,
      prepare: (services) => {
        remember("/data/locked.xlsx", "/data/gone.xlsx");
        const send = services.client.send.bind(services.client);
        services.client.send = ((method: string, body: { path: string; password?: string }) => {
          if (method !== "document.workbook.summarize" || body.password === "open")
            return send(method as never, body as never);
          const type = body.path.includes("locked")
            ? body.password
              ? "Workbook.WrongPassword"
              : "Workbook.PasswordRequired"
            : "Workbook.NotFound";
          return Promise.reject(new ProblemError({ type, path: body.path, message: "m" } as Problem));
        }) as typeof services.client.send;
      },
    }),
  ],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    await userEvent.click(await canvas.findByRole("button", { name: /gone\.xlsx.*File not found/ }));
    await waitFor(() => expect(canvas.getByText("The file does not exist or cannot be reached.")).toBeVisible());

    await userEvent.click(canvas.getByRole("button", { name: /locked\.xlsx.*Password needed/ }));
    const password = await canvas.findByLabelText("Workbook password");
    await userEvent.type(password, "no{Enter}");
    await waitFor(() => expect(canvas.getByText("The password is wrong.")).toBeVisible());
    await userEvent.clear(password);
    await userEvent.type(password, "open{Enter}");
    await expect(
      await canvas.findByRole("button", { name: /locked\.xlsx.*02 presentations · 64 slides/ }),
    ).toBeVisible();
  },
};

/** Worksheets are drawn as they come near, and a search or a jump from step 5 finds those that were not. */
export const ManyWorksheets: Story = {
  decorators: [
    withServices({
      replies: { ...answers, "document.workbook.summarize": () => ({ sheets: sheets(300) }) },
      prepare: () => remember("/data/A.xlsx"),
    }),
  ],
  play: async ({ canvasElement }) => {
    const canvas = within(canvasElement);
    const box = (name: string) => canvas.queryByRole("checkbox", { name: `Use worksheet ${name}` });
    await userEvent.click(await canvas.findByRole("button", { name: /A\.xlsx.*300 presentations/ }));
    await waitFor(() => expect(box("Class 1")).toBeInTheDocument());
    await expect(canvasElement.querySelectorAll("[data-sheet]")).toHaveLength(300);
    await expect(box("Class 200")).toBeNull();

    const search = canvas.getByRole("searchbox", { name: "Search worksheets" });
    await userEvent.type(search, "Class 200");
    await waitFor(() => expect(canvas.getByText("Class 200")).toBeVisible());
    await userEvent.clear(search);
    await waitFor(() => expect(canvas.getByText("Class 1")).toBeVisible());

    await userEvent.click(canvas.getByRole("checkbox", { name: "Select all" }));
    await expect(box("Class 1")).not.toBeChecked();
    await userEvent.click(canvas.getByRole("checkbox", { name: "Select all" }));
    await expect(box("Class 1")).toBeChecked();

    await userEvent.click(canvas.getByRole("button", { name: /^5/ }));
    await expect(box("Class 177")).toBeNull();
    await userEvent.click((await canvas.findAllByTitle("Show this worksheet in step 1"))[176]);
    await waitFor(() => expect(box("Class 177")).toHaveFocus());
  },
};
