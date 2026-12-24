import { createContext, type ReactNode, use } from "react";
import { type StoreApi, useStore } from "zustand";
import { DaemonClient } from "@/daemon/client";
import { createMirror, type Mirror } from "@/daemon/mirror";
import { en } from "@/i18n/en";
import { vi, type Words } from "@/i18n/vi";
import type { Platform } from "@/platform/platform";
import { createPreferences, type Preferences } from "./preferences";

/** What every screen works with. */
export type Services = { client: DaemonClient; mirror: StoreApi<Mirror>; preferences: StoreApi<Preferences> };

export async function createServices(platform: Platform): Promise<Services> {
  const client = new DaemonClient(platform.pipe);
  const mirror = createMirror(client);
  return { client, mirror, preferences: await createPreferences(platform.preferences, navigator.language) };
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

/** The texts of the chosen language. */
export function useWords(): Words {
  return usePreferences((preferences) => preferences.language) === "vi" ? vi : en;
}
