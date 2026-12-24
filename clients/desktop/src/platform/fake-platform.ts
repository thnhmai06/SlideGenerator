import { FakePipe } from "@/daemon/fake-pipe";
import type { Files, Machine, Platform, PreferenceFile, Shell } from "./platform";

/** The platform of the stories: nothing is there, and a story says what it needs otherwise. */
export function fakePlatform(
  over: {
    machine?: Partial<Machine>;
    preferences?: Partial<PreferenceFile>;
    files?: Partial<Files>;
    shell?: Partial<Shell>;
  } = {},
): Platform & { pipe: FakePipe } {
  return {
    pipe: new FakePipe(),
    preferences: { load: async () => null, save: async () => {}, ...over.preferences },
    files: {
      pick: async () => [],
      pickFolder: async () => null,
      savePreview: async () => false,
      modified: async (paths) => paths.map(() => null),
      open: async () => {},
      reveal: async () => {},
      previewUrl: (path) => path,
      readLog: async (_, from) => ({ text: "", end: from }),
      onDrop: () => () => {},
      ...over.files,
    },
    shell: {
      listen: () => {},
      setTitle: () => {},
      setProgress: () => {},
      setTray: () => {},
      notify: () => {},
      show: () => {},
      hide: () => {},
      openPage: async () => {},
      quit: async () => {},
      ...over.shell,
    },
    machine: async () => ({ os: "linux", documents: "/home/user/Documents", tray: true, ...over.machine }),
  };
}
