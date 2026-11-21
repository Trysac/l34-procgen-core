import { test, expect } from "@playwright/test";
import AxeBuilder from "@axe-core/playwright";

// WCAG 2.2 AA with axe (protocol §5): 0 violations on both pages, light and dark.
for (const scheme of ["light", "dark"] as const) {
  test.describe(`${scheme} theme`, () => {
    test.use({ colorScheme: scheme, viewport: { width: 1280, height: 900 } });

    test(`playground has no axe violations and a screenshot (${scheme})`, async ({ page }) => {
      await page.goto("./?g=dungeon.graph&seed=404&rooms=16");
      await expect(page.locator("#status")).toContainText("ok", { timeout: 15_000 });
      const r = await new AxeBuilder({ page }).withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"]).analyze();
      expect(r.violations.map((v) => `${v.id}: ${v.nodes.length}`)).toEqual([]);
      await page.screenshot({ path: `../docs/img/playground-${scheme}.png` });
    });

    test(`compare page has no axe violations (${scheme})`, async ({ page }) => {
      await page.goto("./compare.html");
      await expect(page.getByRole("heading", { name: "C# vs C++ vs WebAssembly" })).toBeVisible();
      const r = await new AxeBuilder({ page }).withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"]).analyze();
      expect(r.violations.map((v) => `${v.id}: ${v.nodes.length}`)).toEqual([]);
      // At phone width the table scrolls sideways: the scroll box must be reachable by keyboard.
      await page.setViewportSize({ width: 375, height: 812 });
      const m = await new AxeBuilder({ page }).withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"]).analyze();
      expect(m.violations.map((v) => `${v.id}: ${v.nodes.length}`)).toEqual([]);
    });
  });
}
