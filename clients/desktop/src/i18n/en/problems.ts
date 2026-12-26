import type { Problem, Problems } from "@/daemon/contract";
import { fileName } from "@/lib/paths";

type Short = { [T in Problem["type"]]: (problem: Problems[T]) => string };
/** `kept`: the worksheet has slides in its file. `inApp`: the path is in the folder of the app, not where results go. */
type Situation = { kept: boolean; inApp: boolean };
type Help = { [T in Problem["type"]]?: (problem: Problems[T], now: Situation) => string };

const drive = (path: string) =>
  /^[A-Za-z]:/.test(path) ? `Drive ${path.slice(0, 2).toUpperCase()}` : "The drive of the folder";
const again = "then click Resume.";
const kept = (now: Situation) => (now.kept ? "The finished part is kept. " : "");

const picture = (source: string, why: string) => `${source}: ${why}`;

/** What a problem is, on a row or in a log line. */
const short: Short = {
  "Workbook.NotFound": (p) => `Cannot find ${fileName(p.path)}`,
  "Workbook.Locked": (p) => `${fileName(p.path)} is open in another program`,
  "Workbook.Corrupt": (p) => `Cannot read ${fileName(p.path)}`,
  "Workbook.PasswordRequired": (p) => `${fileName(p.path)} needs a password`,
  "Workbook.WrongPassword": (p) => `The password for ${fileName(p.path)} is no longer correct`,
  "Workbook.NoRows": (p) => `${fileName(p.path)} has no rows to use`,
  "Worksheet.NotFound": (p) => `Cannot find worksheet “${p.worksheet}” in ${fileName(p.path)}`,
  "Worksheet.InvalidRowFilter": (p) => `The rows chosen in “${p.worksheet}” are not valid`,
  "Worksheet.NoRows": (p) => `“${p.worksheet}” has no rows to use`,
  "Worksheet.ColumnNotFound": (p) => `The worksheet has no column “${p.column}”`,
  "Worksheet.DuplicateColumn": (p) => `Two columns are named “${p.column}”, the first is used`,
  "Template.NotFound": (p) => `Cannot find template ${fileName(p.path)}`,
  "Template.Locked": (p) => `Template ${fileName(p.path)} is open in another program`,
  "Template.Corrupt": (p) => `Cannot read template ${fileName(p.path)}`,
  "Template.PasswordProtected": (p) => `Template ${fileName(p.path)} is password-protected`,
  "Template.InvalidSlide": (p) => `Template ${fileName(p.path)} no longer has slide ${p.slide}`,
  "Template.NothingToReplace": () => "Nothing on the template slide would be replaced",
  "Template.ShapeNotFound": (p) => `The template slide has no picture shape “${p.shape}”`,
  "Template.PlaceholderNotFound": (p) => `The template slide has no placeholder “${p.placeholder}”`,
  "Template.Changed": (p) => `Template ${fileName(p.path)} was changed`,
  "Presentation.Locked": (p) => `${fileName(p.path)} is open in another program`,
  "Presentation.FolderNotWritable": () => "Cannot write to the save folder",
  "Presentation.OverwritesInput": (p) => `${fileName(p.path)} is also a template of this run`,
  "Presentation.UsedByAnotherRun": (p) => `Another run is creating ${fileName(p.path)}`,
  "Presentation.WillOverwrite": (p) => `Replaces ${fileName(p.path)}`,
  "Picture.LinkUnreachable": (p) => picture(p.source, `cannot be downloaded${p.status ? ` (${p.status})` : ""}`),
  "Picture.NotAPicture": (p) => picture(p.source, "is not a picture"),
  "Picture.TooLarge": (p) => picture(p.source, "is too large"),
  "Picture.PathNotFull": (p) => picture(p.source, "is not a full path"),
  "Picture.CropFailed": (p) => picture(p.source, "cannot be cropped"),
  "Picture.ProcessingFailed": (p) => picture(p.source, "the app failed while processing it"),
  "Picture.FallbackNotFound": (p) => picture(p.path, "alternative picture not found"),
  "Generation.NameMissing": () => "The run has no name",
  "Generation.NameTaken": (p) => `There is already a run named “${p.name}”`,
  "Generation.CompileFailed": () => "Some worksheets cannot be created",
  "Settings.OutOfRange": () => "A setting is out of range",
  "Update.CheckFailed": () => "Cannot check for updates",
  "Update.DownloadFailed": () => "Cannot download the update",
  "Protocol.UnknownMessage": () => "The app and its service are different versions",
  "Protocol.InvalidBody": () => "The app and its service are different versions",
  "Daemon.DiskFull": (p) => `${drive(p.path)} is full`,
  "Daemon.NotWritable": () => "The app cannot write to its own folder",
  "Daemon.Failed": () => "Something unexpected went wrong",
};

/** What was lost and what to do about it, for a worksheet that stopped during a run. */
const help: Help = {
  "Workbook.NotFound": () => `Put the file back, ${again}`,
  "Workbook.Locked": () => `Close the file, ${again}`,
  "Workbook.Corrupt": () => `The file may be damaged. Open it in Excel and save it again, ${again}`,
  "Workbook.PasswordRequired": () => `Remove the password from the file, ${again}`,
  "Workbook.WrongPassword": () => `Set the old password on the file again, ${again}`,
  "Worksheet.NotFound": () => `It may have been renamed or deleted. Restore the worksheet, ${again}`,
  "Template.NotFound": () => `Put the template back, ${again}`,
  "Template.Locked": () => `Close the template, ${again}`,
  "Template.Corrupt": () => `The file may be damaged. Open it in PowerPoint and save it again, ${again}`,
  "Template.InvalidSlide": () => `The slide may have been deleted. Restore it, ${again}`,
  "Template.PasswordProtected": () => `The app cannot open a template with a password. Remove the password, ${again}`,
  "Template.Changed": () =>
    "It no longer matches the part already created. Restore the old template and click Resume, or stop and start a new run.",
  "Presentation.Locked": (_, now) => `${kept(now)}Close the file, ${again}`,
  "Presentation.FolderNotWritable": (p) =>
    `If the folder is on a removable drive, plug it in again. Check that you have permission to write to ${p.path}, ${again}`,
  "Daemon.DiskFull": (p, now) =>
    `${now.inApp ? `${drive(p.path)} holds the pictures waiting to be placed in the presentation, not your results. ` : "There is no room left to save the presentation. "}${kept(now)}Free up some space on it, ${again}`,
  "Daemon.NotWritable": (p, now) => `${kept(now)}Check that you have permission to write to ${p.path}, ${again}`,
  "Daemon.Failed": () => "Click Resume to try again. If it still fails, copy the log to report it.",
};

export const problems = { short, help };
