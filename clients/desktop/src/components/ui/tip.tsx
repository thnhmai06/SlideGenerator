import { Icon } from "./icon";

/** A small sign that explains the word beside it, while it has the pointer or the focus. */
export function Tip({ text }: { text: string }) {
  return (
    <button type="button" className="kit-tip" aria-label={text} data-tip={text}>
      <Icon name="info" size={14} />
    </button>
  );
}
