import { type ComponentProps, type ReactNode, useEffect, useRef, useState } from "react";
import { classNames } from "@/components/ui/class-names";

export type Tab = { id: string; label: ReactNode; title?: string; icon?: (active: boolean) => ReactNode };

export type TabPillProps = Omit<ComponentProps<"div">, "onChange" | "ref" | "children"> & {
  tabs: Tab[];
  value: string;
  onChange?: (id: string) => void;
};

/**
 * Tabs with an indicator that slides behind the active one. The indicator is measured from the DOM, because labels
 * differ in length.
 */
export function TabPill({ tabs, value, onChange, className, ...rest }: TabPillProps) {
  const wrapRef = useRef<HTMLDivElement>(null);
  const [box, setBox] = useState<{ left: number; width: number }>();

  // biome-ignore lint/correctness/useExhaustiveDependencies: the active tab moves with the value and the tabs.
  useEffect(() => {
    const wrap = wrapRef.current;
    if (!wrap) return;
    const measure = () => {
      const active = wrap.querySelector<HTMLElement>('[data-tab-active="true"]');
      if (active) setBox({ left: active.offsetLeft, width: active.offsetWidth });
    };
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(wrap);
    return () => observer.disconnect();
  }, [value, tabs.length]);

  return (
    <div ref={wrapRef} role="tablist" className={classNames("sg-tabpill", className)} {...rest}>
      {box ? <span className="sg-tabpill__ind" style={box} /> : null}
      {tabs.map((tab) => {
        const on = tab.id === value;
        return (
          <button
            key={tab.id}
            type="button"
            role="tab"
            aria-selected={on}
            data-tab-active={on}
            title={tab.title}
            className={classNames("sg-tabpill__btn", on && "is-active")}
            onClick={() => onChange?.(tab.id)}
          >
            {tab.icon?.(on)}
            <span>{tab.label}</span>
          </button>
        );
      })}
    </div>
  );
}
