import { type ComponentProps, useState } from "react";
import { classNames } from "@/components/ui/class-names";

export type AvatarProps = ComponentProps<"span"> & { initials: string; src?: string; size?: number };

/** A round picture of a person, or their initials when there is none or it does not load. */
export function Avatar({ initials, src, size = 40, className, style, ...rest }: AvatarProps) {
  const [failed, setFailed] = useState<string>();
  return (
    <span
      className={classNames("sg-avatar", className)}
      style={{ width: size, height: size, fontSize: Math.round(size * 0.35), ...style }}
      {...rest}
    >
      {src && src !== failed ? (
        <img className="sg-avatar__img" src={src} alt="" onError={() => setFailed(src)} />
      ) : (
        initials
      )}
    </span>
  );
}
