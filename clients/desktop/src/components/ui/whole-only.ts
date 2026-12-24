import type { ComponentProps } from "react";

/** For a number input that takes digits only: it would else take signs, dots and exponents. */
export const WHOLE_ONLY: ComponentProps<"input"> = {
  inputMode: "numeric",
  step: 1,
  onBeforeInput: (event) => {
    const { data } = event.nativeEvent as InputEvent;
    if (data && /\D/.test(data)) event.preventDefault();
  },
  onPaste: (event) => {
    if (/\D/.test(event.clipboardData.getData("text"))) event.preventDefault();
  },
};
