import { test, expect } from "@playwright/test";

// Smoke test of the built playground (vite preview on 127.0.0.1:23401, one worker).

test("generates, verifies against the golden fixture and keeps state in the URL", async ({ page }) => {
  await page.goto("./?g=maze.wilson&seed=42&w=11&h=11");
  await expect(page.locator("#status")).toContainText("ok", { timeout: 15_000 });
  await page.getByRole("button", { name: "Verify hash" }).click();
  await expect(page.locator("#hash")).toContainText("matches spec/fixtures ✓");
  await expect(page.locator("#hash")).not.toContainText("MISMATCH");
  await page.locator("#seed").fill("7");
  await page.getByRole("button", { name: "Generate" }).click();
  await expect(page).toHaveURL(/seed=7/);
});

test("every generator renders without errors", async ({ page }) => {
  const errors: string[] = [];
  page.on("pageerror", (e) => errors.push(String(e)));
  await page.goto("./");
  await expect(page.locator("#status")).toContainText("ok", { timeout: 15_000 });
  const ids = await page.locator("#generator option").allTextContents();
  expect(ids).toHaveLength(13);
  for (const id of ids) {
    await page.locator("#generator").selectOption(id);
    await expect(page.locator("#status")).toContainText(/ok|contradiction/);
    await expect(page.locator("#stats tbody tr").first()).toBeVisible();
  }
  expect(errors).toEqual([]);
});

test("invalid parameters are reported, not thrown", async ({ page }) => {
  await page.goto("./?g=maze.prim&seed=1&w=12");
  await expect(page.locator("#status")).toContainText("Some parameters are not valid: w (odd)", { timeout: 15_000 });
});

test("compare mode and presets", async ({ page }) => {
  await page.goto("./");
  await expect(page.locator("#status")).toContainText("ok", { timeout: 15_000 });
  await page.locator("#preset").selectOption({ label: "Inn (building.floorplan)" });
  await expect(page.locator("#floors")).toBeVisible();
  await page.getByRole("radio", { name: "2" }).click();
  await page.locator("#compare").check();
  await expect(page.locator("#fig2")).toBeVisible();
});

test("compare page loads", async ({ page }) => {
  await page.goto("./compare.html");
  await expect(page.getByRole("heading", { name: "C# vs C++ vs WebAssembly" })).toBeVisible();
});
