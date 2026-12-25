import { type MouseEvent, useEffect, useState } from "react";
import { flushSync } from "react-dom";
import type { Theme } from "@/services/preferences";
import { usePreferences, useServices } from "@/services/services";

const DARK = "(prefers-color-scheme: dark)";

/** The chosen theme, whether it is dark now, and a way to choose another that starts under the pointer. */
export function useTheme() {
  const { preferences } = useServices();
  const theme = usePreferences((now) => now.theme);
  const [systemDark, setSystemDark] = useState(() => matchMedia(DARK).matches);
  const isDark = (choice: Theme) => (choice === "system" ? systemDark : choice === "dark");

  useEffect(() => {
    const system = matchMedia(DARK);
    const follow = () => {
      const apply = () => setSystemDark(system.matches);
      if (preferences.getState().theme === "system") reveal(document.querySelector(".kit-themebtn"), null, apply);
      else apply();
    };
    system.addEventListener("change", follow);
    return () => system.removeEventListener("change", follow);
  }, [preferences]);

  const choose = (next: Theme, event: MouseEvent) => {
    const apply = () => preferences.setState({ theme: next });
    if (isDark(next) === isDark(theme)) apply();
    else reveal(event.currentTarget, event, apply);
  };
  return { theme, dark: isDark(theme), choose };
}

/** The web view of Linux. A view transition can end its process, and on some systems the app (WebKit bug 321683). */
const isWebKitGtk = /Linux/.test(navigator.userAgent) && !/Chrome/.test(navigator.userAgent);

/** Spreads the new colours like a drop of water. A key press has no pointer: the drop falls on the control itself. */
function reveal(from: Element | null, pointer: MouseEvent | null, apply: () => void): void {
  const still = matchMedia("(prefers-reduced-motion: reduce)").matches;
  const root = document.querySelector<HTMLElement>(".kit-root");
  if (isWebKitGtk && root && !still) {
    fade(root, apply);
    return;
  }
  if (!from || !document.startViewTransition || still) {
    apply();
    return;
  }
  const box = from.getBoundingClientRect();
  const pressed = pointer && (pointer.clientX || pointer.clientY);
  const x = pressed ? pointer.clientX : box.left + box.width / 2;
  const y = pressed ? pointer.clientY : box.top + box.height / 2;
  const radius = Math.hypot(Math.max(x, innerWidth - x), Math.max(y, innerHeight - y));
  const clip = (size: number) => `circle(${size}px at ${x}px ${y}px)`;
  document
    .startViewTransition(() => flushSync(apply))
    .ready.then(
      () =>
        document.documentElement.animate(
          { clipPath: [clip(0), clip(radius)] },
          { duration: 650, easing: "cubic-bezier(.4,0,.2,1)", pseudoElement: "::view-transition-new(root)" },
        ),
      () => {}, // another change came first
    );
}

const FADE = 300;
let faded: string[] | null = null;
let fadeEnd = 0;

/** Turns the colours of the theme gradually. They are variables, so all that is drawn with them follows as one. */
function fade(root: HTMLElement, apply: () => void): void {
  faded ??= registerColours();
  clearTimeout(fadeEnd);
  root.style.transition = faded.map((name) => `${name} ${FADE}ms`).join();
  root.dataset.fading = "";
  root.getBoundingClientRect(); // the transition starts from what is drawn now
  flushSync(apply);
  fadeEnd = window.setTimeout(() => {
    root.style.transition = "";
    delete root.dataset.fading;
  }, FADE);
}

/** Only a variable that is known to be a colour can change gradually. Returns those that the dark theme sets. */
function registerColours(): string[] {
  const rules = [...document.styleSheets].flatMap((sheet) => [...sheet.cssRules]);
  const names = rules.flatMap((rule) => {
    if (!(rule instanceof CSSStyleRule) || !rule.selectorText.split(",").includes(".dark")) return [];
    const { style } = rule;
    return [...style].filter((name) => name.startsWith("--") && CSS.supports("color", style.getPropertyValue(name)));
  });
  for (const name of names) CSS.registerProperty({ name, syntax: "<color>", inherits: true, initialValue: "black" });
  return names;
}
