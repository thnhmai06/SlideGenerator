/**
 * Cuts the notes of a version out of `CHANGELOG.md`, in the form that the daemon reads (`ReleaseNotes`). While the
 * version has no section of its own, they are those under `[Unreleased]`.
 */
export function releaseNotes(changelog: string, version: string, date: string): string {
  const sections = changelog.replaceAll("\r\n", "\n").split(/^## /m).slice(1);
  const of = (name: string) => sections.find((section) => section.startsWith(`[${name}]`));
  const section = of(version) ?? of("Unreleased");
  if (!section) throw new Error(`CHANGELOG.md has no section for ${version}.`);
  const notes = section
    .slice(section.indexOf("\n"))
    .replace(/^\[[^\]]+\]: .*$/gm, "")
    .trim();
  return `Date: ${date}\n\n${notes}\n`;
}
