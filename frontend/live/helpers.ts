import { expect, type Page } from "@playwright/test";

// Only record whether a token was present, never the token or credentials.
export async function submit(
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

export async function signUp(page: Page, displayName: string) {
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

export async function createWorkspace(page: Page, name: string) {
  await page.getByLabel("Workspace name").fill(name);
  await submit(page, "Create workspace", "/api/workspaces", 201);
  await expect(page.getByRole("heading", { name: "Settings" })).toBeVisible();
  await expect(page.locator("main header")).toContainText(name);
  await expect(page.getByText("Owner", { exact: true })).toBeVisible();
  return page
    .getByRole("combobox", { name: "Workspace", exact: true })
    .inputValue();
}
