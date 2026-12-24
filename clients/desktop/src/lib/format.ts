const number = new Intl.NumberFormat();

/** A number as the region of the machine writes it, whatever the language of the app. */
export const formatNumber = (value: number) => number.format(value);

const twoDigits = new Intl.NumberFormat(undefined, { minimumIntegerDigits: 2 });

/** A count in a head or a total: one under ten is written with two digits. */
export const formatCount = (value: number) => twoDigits.format(value);
