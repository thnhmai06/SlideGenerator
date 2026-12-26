import type { Status } from "@/daemon/contract";
import type { Age } from "@/features/runs/runs";
import { formatCount } from "@/lib/format";

const many = (count: number, one: string, more = `${one}s`) => `${formatCount(count)} ${count === 1 ? one : more}`;
const runs_ = (count: number) => many(count, "run");
const sheets = (count: number) => many(count, "worksheet");
const presentations = (count: number) => many(count, "presentation");

/** The two tabs of the runs: Progress and Results. */
export const runs = {
  progress: {
    title: "Progress",
    subtitle: "Follow the runs in progress.",
    empty: "No runs in progress",
    emptyText: "A new run appears here as soon as you click Run.",
    create: "New run",
  },
  results: {
    title: "Results",
    subtitle: "Review finished runs.",
    empty: "No results yet",
    emptyText: "Runs that finish, are stopped or fail are listed here.",
  },
  status: {
    Pending: "Waiting",
    Running: "Running",
    Paused: "Paused",
    Complete: "Done",
    Failed: "Failed",
    Cancelled: "Stopped",
  } satisfies Record<Status, string>,
  underWay: { pause: "Pausing…", stop: "Stopping…", delete: "Deleting…" },
  age: {
    today: "Today",
    yesterday: "Yesterday",
    thisWeek: "Earlier this week",
    lastWeek: "Last week",
    thisMonth: "Earlier this month",
    lastMonth: "Last month",
    thisYear: "Earlier this year",
    lastYear: "Last year",
    older: "Older",
  } satisfies Record<Age, string>,
  row: {
    slide: (slide: string) => `Slide ${slide}`,
    toWarning: (count: number) => `Go to ${many(count, "warning")}`,
    warningTitle: "Warnings",
    warningText: "Something did not turn out the way it was set up.",
    errorTitle: "Error",
    errorText: "A worksheet could not be created. Click to go to the error.",
    toError: "Go to the error",
    toFailed: "Failed, go to the error",
    failed: "Failed",
    matching: (count: number) => `${formatCount(count)} matching`,
    newRun: "New run",
    newResult: "Just finished",
  },
  item: {
    run: "the run",
    workbook: (name: string) => `workbook ${name}`,
    worksheet: (name: string) => `worksheet ${name}`,
    pause: (what: string) => `Pause ${what}`,
    resume: (what: string) => `Resume ${what}`,
    stop: (what: string) => `Stop ${what}`,
    remove: (what: string) => `Delete ${what} from Results`,
    choose: (what: string) => `Select ${what}`,
    openFolder: "Open folder",
    openFolderOf: (path: string) => `Open folder ${path}`,
    openFile: (name: string) => `Open presentation ${name}`,
    noFolder: (path: string, opened: string) =>
      `The folder ${path} was not found. Opened the nearest folder instead: ${opened}.`,
    noFile: (name: string, folder: string) =>
      `The presentation ${name} was not found in ${folder}. It may have been moved or deleted.`,
    started: "Started at",
    failedAt: "Failed at",
    finishedAt: "Finished at",
    tip: (created: string, ended: { at: string; failed: boolean } | null, folder: string) =>
      `Created ${created}${ended ? ` · ${ended.failed ? "failed" : "finished"} ${ended.at}` : ""}\nSaved in ${folder}`,
    hidden: (count: number) => `Hiding ${many(count, "worksheet")} that ${count === 1 ? "does" : "do"} not match.`,
    showAll: "Show all",
    toTop: ["Move", "to", "top"],
    toBottom: ["Move", "to", "bottom"],
    toTopOf: (name: string) => `Move the run ${name} to the top`,
    toBottomOf: (name: string) => `Move the run ${name} to the bottom`,
    toTopTip: "Move to the front of the queue",
    toBottomTip: "Move to the end of the queue",
  },
  filter: { name: "Status", tip: "Filter by status", all: "Select all statuses" },
  frame: {
    counts: (running: number, all: number) => `${running ? `${formatCount(running)} running · ` : ""}${runs_(all)}`,
    search: "Search runs, workbooks, worksheets…",
    choose: "Select",
    leave: "Stop selecting",
    leaveTip: "Stop selecting (Esc)",
    chooseAll: "Select all",
    chosen: (runs: number, worksheets: number) => `${runs_(runs)}, ${sheets(worksheets)} selected`,
    found: (count: number) => `Found ${runs_(count)}`,
    noMatch: "No matching runs",
    noMatchText: "Try other keywords or clear some statuses.",
    clear: "Clear search and filter",
    pause: "Pause",
    resume: "Resume",
    stop: "Stop",
    delete: "Delete",
    /** `count` is of the selected worksheets; without it the action is for everything. */
    action: (verb: string, count: number | null) =>
      count === null ? `${verb} all` : `${verb} (${formatCount(count)})`,
  },
  confirm: {
    stopTitle: (count: number) => `Stop ${sheets(count)}?`,
    stop: "Stop",
    stopAllTitle: (runs: number) => `Stop everything (${runs_(runs)})?`,
    stopAll: "Stop all",
    kept: "Finished slides are saved and stay in the file.",
    keptOf: (count: number) => `The finished slides of ${sheets(count)} are saved and stay in the files.`,
    noResume: "A stopped run cannot be resumed.",
    deleteTitle: (count: number) => `Delete ${sheets(count)} from Results?`,
    delete: "Delete from Results",
    deleteAllTitle: (runs: number, count: number) => `Delete everything (${runs_(runs)}, ${sheets(count)})?`,
    deleteAll: "Delete all",
    history: "Their history and log will be deleted.",
    filesStay: (count: number) =>
      `${presentations(count)} already created ${count === 1 ? "stays" : "stay"} on this computer.`,
    short: (count: number) => `${formatCount(count)} of them ${count === 1 ? "is" : "are"} missing slides.`,
    noRetry: "Failed worksheets can no longer be resumed.",
    emptied: (names: string[]) =>
      `${names.length === 1 ? "The run" : "The runs"} ${names.map((name) => `“${name}”`).join(", ")} will be deleted, because no worksheets are left in ${names.length === 1 ? "it" : "them"}.`,
    hidden: (count: number) => `This includes ${sheets(count)} currently hidden.`,
  },
};
