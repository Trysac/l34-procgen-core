import { defineConfig } from "@playwright/test";

// One worker, one browser (protocol §3.0.3). The preview server binds to 127.0.0.1:23401 (port block 234xx).
export default defineConfig({
  testDir: "e2e",
  workers: 1,
  retries: 0,
  reporter: [["line"]],
  use: { baseURL: "http://127.0.0.1:23401/", trace: "off" },
  projects: [{ name: "chromium", use: { browserName: "chromium" } }],
  webServer: { command: "npx vite preview --host 127.0.0.1 --port 23401 --strictPort", url: "http://127.0.0.1:23401/", reuseExistingServer: false, timeout: 60_000 },
});
