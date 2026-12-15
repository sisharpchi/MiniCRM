import { expect, test, type Page } from "@playwright/test";

// Only record whether a token was present, never the token or credentials.
async function submit(
  page: Page,
  button: string,
  path: string,
  status: number,
) {
  const [csrf, response] = await Promise.all([
    page.waitForResponse("**/api/auth/csrf"),
    page.waitForResponse(
      (r) =>
        new URL(r.url()).pathname === path && r.request().method() === "POST",
    ),
    page.getByRole("button", { name: button, exact: true }).click(),
  ]);
  expect(csrf.status()).toBe(200);
  expect(Boolean(await response.request().headerValue("x-csrf-token"))).toBe(
    true,
  );
  expect(response.status()).toBe(status);
}

async function signUp(page: Page, displayName: string) {
  const email = crypto.randomUUID() + "@example.test";
  const password = crypto.randomUUID();
  await page.getByRole("button", { name: "Create account" }).click();
  await page.getByLabel("Your name").fill(displayName);
  await page.getByLabel("Email").fill(email);
  await page.getByLabel("Password").fill(password);
  await submit(page, "Create account", "/api/auth/register", 201);
  await expect(page.getByText(/Account created/)).toBeVisible();
  await page.getByLabel("Password").fill(password);
  await submit(page, "Sign in", "/api/auth/login", 200);
  await expect(
    page.getByRole("heading", { name: "Choose a workspace" }),
  ).toBeVisible();
}

async function createWorkspace(page: Page, name: string) {
  await page.getByLabel("Workspace name").fill(name);
  await submit(page, "Create workspace", "/api/workspaces", 201);
  await expect(page.getByRole("heading", { name: "Settings" })).toBeVisible();
  await expect(page.locator("main header")).toContainText(name);
  await expect(page.getByText("Owner", { exact: true })).toBeVisible();
  return page
    .getByRole("combobox", { name: "Workspace", exact: true })
    .inputValue();
}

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
