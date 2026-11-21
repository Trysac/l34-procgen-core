import { defineConfig } from "vitest/config";
import { resolve } from "node:path";

export default defineConfig({
  base: "./",
  build: {
    target: "es2022",
    assetsInlineLimit: 0,
    rollupOptions: { input: { main: resolve(import.meta.dirname, "index.html"), compare: resolve(import.meta.dirname, "compare.html") } },
  },
  server: { host: "127.0.0.1", port: 23400, strictPort: true },
  test: { include: ["tests/**/*.test.ts"], environment: "node", pool: "threads", maxWorkers: 2 },
});
