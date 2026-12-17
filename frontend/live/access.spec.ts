import { expect, test, type Page } from "@playwright/test";
import { signUp, createWorkspace, submit } from "./helpers";

// Send these probes with the browser's actual localhost cookie policy.
function readStatus(page: Page, path: string) {
  return page.evaluate(
    async (url) => (await fetch(url, { cache: "no-store" })).status,
    path,
  );
}

async function logout(page: Page) {
  await submit(page, "Sign out", "/api/auth/logout", 204);
  await expect(page.getByRole("button", { name: "Sign in" })).toBeVisible();
  expect(await readStatus(page, "/api/auth/me")).toBe(401);
}

test("W1 sign in, create, switch, sign out and deny another account", async ({
  page,
}) => {
  const [anonymous] = await Promise.all([
    page.waitForResponse("**/api/auth/me"),
    page.goto("/"),
  ]);
  expect(
    anonymous.status(),
    "local API must require an authenticated session",
  ).toBe(401);
  await signUp(page, "First operator");
  const rejected = await page.evaluate(
    async () =>
      (
        await fetch("/api/workspaces", {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ name: "Missing token" }),
        })
      ).status,
  );
  expect(rejected).toBe(403);

  const atlas = await createWorkspace(page, "Atlas");
  const picker = page.getByRole("combobox", { name: "Workspace", exact: true });
  await picker.selectOption({ label: "Create or join" });
  const bravo = await createWorkspace(page, "Bravo");
  expect(bravo).not.toBe(atlas);
  await picker.selectOption(atlas);
  await expect(page.locator("main header")).toContainText("Atlas");
  await expect(page.getByText("First operator", { exact: true })).toBeVisible();
  await page.reload();
  await expect(picker).toHaveValue(atlas);
  const directory = "/api/workspaces/" + encodeURIComponent(atlas) + "/members";
  expect(await readStatus(page, directory)).toBe(200);
  await logout(page);
  expect(await readStatus(page, directory)).toBe(401);

  await signUp(page, "Second operator");
  expect(await readStatus(page, directory)).toBe(403);
  await page.goto("/w/" + encodeURIComponent(atlas) + "/settings");
  await expect(page.getByRole("alert")).toContainText("access");
  await expect(page.getByText("First operator")).toHaveCount(0);
  await expect(page.getByText("Atlas")).toHaveCount(0);
  await logout(page);
});
