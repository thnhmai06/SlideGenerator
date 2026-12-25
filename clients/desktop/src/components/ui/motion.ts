/** Whether the user asked the system for less motion. */
export const isStill = () => matchMedia("(prefers-reduced-motion: reduce)").matches;

export const EASING = "cubic-bezier(.33,1,.68,1)";
