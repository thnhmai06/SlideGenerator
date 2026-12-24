import type { ReactNode } from "react";
import { createPortal } from "react-dom";

/** Draws at the root of the app: a section clips what sticks out of it. */
export function AtRoot({ children }: { children: ReactNode }) {
  return createPortal(children, document.querySelector(".kit") ?? document.body);
}
