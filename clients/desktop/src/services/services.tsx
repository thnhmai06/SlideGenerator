import { createContext, type ReactNode, use } from "react";
import { type StoreApi, useStore } from "zustand";
import { DaemonClient } from "@/daemon/client";
import { createMirror, type Mirror } from "@/daemon/mirror";
import { en, type Words } from "@/i18n/en";
import { vi } from "@/i18n/vi";
import type { Files, Machine, Platform, Shell } from "@/platform/platform";
import { createLeaving, type Leaving } from "./leaving";
import { createNavigation, type Navigation } from "./navigation";
import { createPreferences, type Language, type Preferences } from "./preferences";

/** What every screen works with. */
export type Services = {
  client: DaemonClient;
  mirror: StoreApi<Mirror>;
  preferences: StoreApi<Preferences>;
  navigation: StoreApi<Navigation>;
  files: Files;
  shell: Shell;
  leaving: Leaving;
  machine: Machine;
};

export async function createServices(platform: Platform): Promise<Services> {
  const client = new DaemonClient(platform.pipe);
  const mirror = createMirror(client);
  const [preferences, machine] = await Promise.all([createPreferences(platform.preferences), platform.machine()]);
  const { files, shell } = platform;
  const leaving = createLeaving(client, mirror, platform);
  return { client, mirror, preferences, navigation: createNavigation(), files, shell, leaving, machine };
}

const ServicesContext = createContext<Services | null>(null);

export function ServicesProvider({ services, children }: { services: Services; children: ReactNode }) {
  return <ServicesContext value={services}>{children}</ServicesContext>;
}

export function useServices(): Services {
  const services = use(ServicesContext);
  if (!services) throw new Error("ServicesProvider is missing");
  return services;
}

/** A part of what the daemon says. The component draws again when that part changes. */
export function useMirror<T>(select: (mirror: Mirror) => T): T {
  return useStore(useServices().mirror, select);
}

export function usePreferences<T>(select: (preferences: Preferences) => T): T {
  return useStore(useServices().preferences, select);
}

export function useNavigation<T>(select: (navigation: Navigation) => T): T {
  return useStore(useServices().navigation, select);
}

export const wordsOf = (language: Language): Words => (language === "vi" ? vi : en);

/** The texts of the chosen language. */
export function useWords(): Words {
  return wordsOf(usePreferences((preferences) => preferences.language));
}
