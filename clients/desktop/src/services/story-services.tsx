import type { Decorator } from "@storybook/react-vite";
import { type ReactNode, useEffect, useState } from "react";
import { fakePlatform } from "@/platform/fake-platform";
import type { Language } from "./preferences";
import { createServices, type Services, ServicesProvider } from "./services";

type Replies = Record<string, (body: never) => unknown>;
type Setup = Parameters<typeof fakePlatform>[0] & {
  language?: Language;
  /** What the daemon answers, by request. One that is not listed is never answered. */
  replies?: Replies;
  /** Runs before the story is drawn, such as to open some workbooks. */
  prepare?: (services: Services) => void;
};

/** Draws a story inside the app, with a daemon that answers what `replies` says. */
export function withServices({ language = "en", replies = {}, prepare, ...over }: Setup = {}): Decorator {
  return (Story) => (
    <Ready
      open={async () => {
        const platform = fakePlatform(over);
        const answers: Replies = { "run.list": () => ({ revision: 0, runs: [] }), ...replies };
        platform.pipe.reply = (message, body) => answers[message]?.(body as never);
        const services = await createServices(platform);
        services.preferences.setState({ language });
        platform.pipe.connect();
        prepare?.(services);
        return services;
      }}
    >
      <Story />
    </Ready>
  );
}

function Ready({ open, children }: { open: () => Promise<Services>; children: ReactNode }) {
  const [services, setServices] = useState<Services | null>(null);
  // biome-ignore lint/correctness/useExhaustiveDependencies: a story is set up once
  useEffect(() => {
    let here = true;
    void open().then((opened) => here && setServices(opened));
    return () => {
      here = false;
    };
  }, []);
  return services ? <ServicesProvider services={services}>{children}</ServicesProvider> : null;
}
