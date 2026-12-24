/** What two names have in common when the daemon takes them for one: see `Naming.Names` there. */
export const nameKey = (name: string) => name.trim().normalize("NFC").toLowerCase();
