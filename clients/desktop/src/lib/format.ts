const number = new Intl.NumberFormat();

/** A number as the region of the machine writes it, whatever the language of the app. */
export const formatNumber = (value: number) => number.format(value);

const twoDigits = new Intl.NumberFormat(undefined, { minimumIntegerDigits: 2 });

/** A count in a head or a total: one under ten is written with two digits. */
export const formatCount = (value: number) => twoDigits.format(value);

const percent = new Intl.NumberFormat(undefined, { style: "percent" });
export const formatPercent = (part: number) => percent.format(part);

// Making a formatter is slow, and a long log writes hundreds of times.
const day = new Intl.DateTimeFormat(undefined, { day: "2-digit", month: "2-digit", year: "numeric" });
const clock = new Intl.DateTimeFormat(undefined, { hour: "2-digit", minute: "2-digit", second: "2-digit" });
export const formatDate = (at: string) => day.format(new Date(at));
/** The date, which always carries the year, and the time to the second. */
export const formatDateTime = (at: string) => `${formatDate(at)} ${clock.format(new Date(at))}`;
