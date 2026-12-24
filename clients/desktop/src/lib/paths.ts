import type { Machine } from "@/platform/platform";

type Os = Machine["os"];

export const EXTENSIONS = {
  workbook: ["xls", "xlsx", "xltx", "xlsb", "csv", "tsv"],
  template: ["pptx", "potx"],
  image: ["png", "jpg", "jpeg", "gif", "bmp", "webp", "tif", "tiff"],
};
export type FileKind = keyof typeof EXTENSIONS;

const lastSeparator = (path: string) => Math.max(path.lastIndexOf("/"), path.lastIndexOf("\\"));

export const fileName = (path: string) => path.slice(lastSeparator(path) + 1);
export const folderOf = (path: string) => path.slice(0, lastSeparator(path));
/** The name of a file without its extension. */
export const stem = (path: string) => fileName(path).replace(/\.[^.]+$/, "");
export const joinPath = (os: Os, folder: string, name: string) => folder + (os === "windows" ? "\\" : "/") + name;

/** What two paths of one file have in common. Only Linux tells files apart by the case of their letters. */
export const pathKey = (os: Os, path: string) => (os === "linux" ? path : path.toLowerCase());

export const isKind = (path: string, kind: FileKind) =>
  EXTENSIONS[kind].some((extension) => path.toLowerCase().endsWith(`.${extension}`));

/** A pasted path without what "Copy as path" and an editor add to it. */
export const cleanPath = (typed: string) =>
  typed
    // biome-ignore lint/suspicious/noControlCharactersInRegex: control characters are what is removed
    .replace(/[\u0000-\u001f\u007f]/g, "")
    .replace(/^\s+/, "")
    .replace(/^"(.*)"\s*$/, "$1");

/** Whether these characters can be part of a path. The rest is judged once the field is left. */
export const canType = (os: Os, typed: string) =>
  os !== "windows" || (!/[<>"|?*]/.test(typed) && !typed.replace(/^[A-Za-z]:/, "").includes(":"));

/** The path as the file system writes it. */
export const settlePath = (os: Os, typed: string) =>
  os === "windows" ? typed.trim().replace(/\//g, "\\") : typed.trim();

export type PathProblem =
  | { type: "empty" | "notFull" | "badEnd" | "tooLong" }
  | { type: "reserved"; name: string }
  | { type: "extension"; extensions: string[] };

/** Why a typed path cannot be right, or `null`. Whether anything is there is for the daemon to say. */
export function pathProblem(os: Os, typed: string, kind: FileKind | "folder"): PathProblem | null {
  const path = settlePath(os, typed);
  if (!path) return { type: "empty" };
  const windows = os === "windows";
  const root = path.match(windows ? /^([A-Za-z]:\\|\\\\[^\\]+\\[^\\]+)/ : /^\//);
  if (!root) return { type: "notFull" };
  const parts = path
    .slice(root[0].length)
    .split(windows ? "\\" : "/")
    .filter((part) => part && part !== "." && part !== "..");
  if (windows) {
    if (parts.some((part) => /[ .]$/.test(part))) return { type: "badEnd" };
    const reserved = parts.find((part) => /^(con|prn|aux|nul|com[1-9]|lpt[1-9])\s*(\.|$)/i.test(part));
    if (reserved) return { type: "reserved", name: reserved };
  }
  if (parts.some((part) => part.length > 255)) return { type: "tooLong" };
  if (kind !== "folder" && !isKind(path, kind)) return { type: "extension", extensions: EXTENSIONS[kind] };
  return null;
}
