import { fileURLToPath } from "node:url";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

const host = process.env.TAURI_DEV_HOST;

// https://vite.dev/config/
export default defineConfig(({ mode }) => ({
  plugins: [react()],
  resolve: {
    alias: {
      // Playwright drives the app in a browser, where a bridge stands in for Tauri.
      ...(mode === "e2e" && { "@/platform/tauri": fileURLToPath(new URL("./e2e/platform.ts", import.meta.url)) }),
      "@": fileURLToPath(new URL("./src", import.meta.url)),
    },
  },

  // Vite options tailored for Tauri development and only applied in `tauri dev` or `tauri build`
  clearScreen: false, // keep Rust errors visible
  server: {
    port: 1420, // Tauri expects a fixed port
    strictPort: true,
    host: host || false,
    hmr: host ? { protocol: "ws", host, port: 1421 } : undefined,
    watch: { ignored: ["**/src-tauri/**"] },
    // The logos are links into the assets that the whole project shares.
    fs: { allow: [".", "../../assets"] },
  },
}));
