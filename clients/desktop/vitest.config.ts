import { fileURLToPath } from "node:url";
import { storybookTest } from "@storybook/addon-vitest/vitest-plugin";
import { playwright } from "@vitest/browser-playwright";
import { defineConfig, mergeConfig } from "vitest/config";
import viteConfig from "./vite.config.ts";

export default mergeConfig(
  viteConfig({ command: "serve", mode: "test" }),
  defineConfig({
    // Only the app needs a certain port. Tests of two checkouts can run at the same time.
    server: { strictPort: false },
    test: {
      projects: [
        { extends: true, test: { name: "unit", include: ["{src,scripts}/**/*.test.ts"], environment: "node" } },
        {
          extends: true,
          plugins: [storybookTest({ configDir: fileURLToPath(new URL(".storybook", import.meta.url)) })],
          test: {
            name: "stories",
            browser: { enabled: true, headless: true, provider: playwright(), instances: [{ browser: "chromium" }] },
          },
        },
      ],
    },
  }),
);
