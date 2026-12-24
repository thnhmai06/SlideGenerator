const number = new Intl.NumberFormat();

/** A number as the region of the machine writes it, whatever the language of the app. */
export const formatNumber = (value: number) => number.format(value);
