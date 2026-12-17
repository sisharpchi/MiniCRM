import { test, expect, type Page } from "@playwright/test";
import AxeBuilder from "@axe-core/playwright";

const identity = {
  userId: "one",
  email: "pilot@example.test",
  displayName: "Pilot",
};
const teams = [
  { id: "atlas", name: "Atlas", role: "owner" },
  { id: "bravo", name: "Bravo", role: "member" },
];
const list = (items: unknown[]) => ({ items, nextCursor: null });

async function session(page: Page) {
  await page.route("**/api/**", async (route) => {
    const path = new URL(route.request().url()).pathname;
    switch (path) {
      case "/api/auth/me":
        return route.fulfill({ json: identity });
      case "/api/auth/csrf":
        return route.fulfill({ json: { token: "test-only" } });
      case "/api/workspaces":
        return route.fulfill({ json: list(teams) });
      case "/api/workspaces/atlas/invites":
        return route.fulfill({ json: list([]) });
      case "/api/workspaces/bravo/members":
        return route.fulfill({
          json: list([{ ...identity, displayName: "O‘ktam", role: "member" }]),
        });
      default:
        return route.fulfill({ status: 404, json: { code: "missing" } });
    }
  });
}

test("W1 checks membership before loading a direct link", async ({ page }) => {
  await session(page);
  let fetched = false;
  await page.route("**/api/workspaces/foreign/**", (route) => {
    fetched = true;
    return route.abort();
  });
  await page.goto("/w/foreign/settings");
  await expect(page.getByRole("alert")).toContainText("access");
  expect(fetched).toBe(false);
});

test("W3 switch by keyboard on a phone ignores a late directory response", async ({
  page,
}) => {
  await page.setViewportSize({ width: 360, height: 720 });
  await session(page);
  let release!: () => void;
  const delay = new Promise<void>((resolve) => {
    release = resolve;
  });
  await page.route("**/api/workspaces/atlas/members*", async (route) => {
    await delay;
    await route.fulfill({
      json: list([
        { ...identity, displayName: "Old workspace", role: "owner" },
      ]),
    });
  });
  const started = page.waitForRequest("**/api/workspaces/atlas/members*");
  await page.goto("/w/atlas/settings");
  await started;
  const picker = page.getByRole("combobox", { name: "Workspace", exact: true });
  await picker.focus();
  await picker.press("ArrowDown");
  await picker.press("Enter");
  await expect(page.getByText("O‘ktam")).toBeVisible();
  release();
  await expect(page.getByText("Old workspace")).toHaveCount(0);
  await expect(page.getByRole("button", { name: "Create code" })).toHaveCount(
    0,
  );
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(
    360,
  );
});
test("W2 previews the destination and discards edited codes before accepting", async ({
  page,
}) => {
  await session(page);
  let accepted = 0;
  let joined = false;
  const pilot = { id: "pilot", role: "member", name: "Пилот" };
  await page.route("**/api/workspaces", (route) =>
    route.fulfill({ json: list(joined ? [pilot] : []) }),
  );
  await page.route("**/api/workspaces/pilot/members*", (route) =>
    route.fulfill({ json: list([]) }),
  );
  await page.route("**/api/invites/*", async (route) => {
    const req = route.request();
    expect(req.headers()["x-csrf-token"]).toBe("test-only");
    expect(req.method()).toBe("POST");
    if (req.url().endsWith("/preview"))
      return route.fulfill({ json: { name: pilot.name } });
    expect(req.postDataJSON()).toEqual({ code: "edited" });
    accepted++;
    joined = true;
    return route.fulfill({ json: pilot });
  });
  await page.goto("/");
  await page.getByLabel("Join code").fill("sample");
  await page.getByRole("button", { name: "Preview" }).click();
  await expect(page.getByText(pilot.name)).toBeVisible();
  expect(accepted).toBe(0);
  await page.getByLabel("Join code").fill("edited");
  await expect(
    page.getByRole("button", { name: "Join as member" }),
  ).toHaveCount(0);
  await page.getByRole("button", { name: "Preview" }).click();
  await page.getByRole("button", { name: "Join as member" }).click();
  await expect(page).toHaveURL(/pilot\/settings$/);
  expect(accepted).toBe(1);
});

test("W2 owner can revoke a single-use code and confirm removal", async ({
  page,
}) => {
  await session(page);
  let invited = false;
  let removed = false;
  await page.route("**/api/workspaces/atlas/invites*", (route) => {
    const invite = {
      id: "code",
      state: "active",
      expiresAt: "2026-12-17T12:00:00Z",
    };
    if (route.request().method() === "POST") {
      invited = true;
      return route.fulfill({
        status: 201,
        json: { ...invite, code: "shown-once" },
      });
    }
    return route.fulfill({ json: list(invited ? [invite] : []) });
  });
  await page.route("**/api/workspaces/atlas/invites/code", (route) => {
    expect(route.request().method()).toBe("DELETE");
    invited = false;
    return route.fulfill({ status: 204 });
  });
  await page.route("**/api/workspaces/atlas/members*", (route) =>
    route.fulfill({
      json: list(removed ? [] : [{ ...identity, role: "member" }]),
    }),
  );
  await page.route("**/api/workspaces/atlas/members/one", (route) => {
    expect(route.request().method()).toBe("DELETE");
    removed = true;
    return route.fulfill({ status: 204 });
  });
  await page.goto("/w/atlas/settings");
  await page.getByRole("button", { name: "Create code" }).click();
  await expect(page.getByText("shown-once")).toBeVisible();
  await page.getByRole("button", { name: "Revoke" }).click();
  await expect(page.getByText("shown-once")).toHaveCount(0);
  await page.getByRole("button", { name: "Remove" }).click();
  await page.keyboard.press("Escape");
  await expect(page.getByRole("button", { name: "Remove" })).toBeFocused();
  expect(removed).toBe(false);
  await page.keyboard.press("Enter");
  await page
    .getByRole("dialog")
    .getByRole("button", { name: "Remove" })
    .click();
  await expect(
    page.getByText(identity.displayName, { exact: true }),
  ).toHaveCount(0);
  expect(removed).toBe(true);
});

test("W1 a lost membership clears the workspace instead of showing stale data", async ({
  page,
}) => {
  await session(page);
  await page.route("**/api/workspaces/bravo/members*", (route) =>
    route.fulfill({ status: 403, json: { code: "access_denied" } }),
  );
  await page.goto("/w/bravo/settings");
  await expect(page.getByRole("alert")).toContainText("access");
  await expect(page.getByRole("heading", { name: "Team" })).toHaveCount(0);
});

test("W1 expired session, manual login, logout and CSRF renewal", async ({
  page,
}) => {
  await session(page);
  let signedIn = false;
  let registered = false;
  let token = 0;
  await page.route("**/api/auth/*", (route) => {
    const req = route.request();
    if (req.url().endsWith("/me"))
      return route.fulfill(
        signedIn ? { json: identity } : { status: 401, json: {} },
      );
    if (req.url().endsWith("/csrf"))
      return route.fulfill({ json: { token: String(++token) } });
    expect(req.headers()["x-csrf-token"]).toBe(String(token));
    expect(req.method()).toBe("POST");
    if (req.url().endsWith("/register")) {
      registered = true;
      return route.fulfill({ status: 201, json: { id: "one" } });
    }
    signedIn = req.url().endsWith("/login");
    return route.fulfill(signedIn ? { json: identity } : { status: 204 });
  });
  await page.goto("/w/bravo/settings");
  await expect(page.getByRole("alert")).toContainText("sign in again");
  await page.getByRole("button", { name: "Create account" }).click();
  await page.getByLabel("Your name").fill(identity.displayName);
  await page.getByLabel("Email").fill(identity.email);
  const value = crypto.randomUUID();
  await page.getByLabel("Password").fill(value);
  await page.getByRole("button", { name: "Create account" }).click();
  await expect(page.getByText(/Account created/)).toBeVisible();
  expect(registered).toBe(true);
  expect(signedIn).toBe(false);
  await page.getByLabel("Password").fill(value);
  await page.getByRole("button", { name: "Sign in" }).click();
  await expect(page.getByText("O‘ktam")).toBeVisible();
  await page.getByRole("button", { name: "Sign out" }).click();
  await expect(page.getByRole("button", { name: "Sign in" })).toBeVisible();
  expect(token).toBe(3);
});

test("W1 create a workspace after an offline and throttled attempt", async ({
  page,
}) => {
  await session(page);
  let attempts = 0;
  const workspace = { id: "new", name: "New team", role: "owner" };
  await page.route("**/api/workspaces", (route) => {
    if (route.request().method() === "GET")
      return route.fulfill({ json: list(attempts === 3 ? [workspace] : []) });
    attempts++;
    if (attempts === 1) return route.abort();
    if (attempts === 2)
      return route.fulfill({ status: 429, json: { code: "limited" } });
    return route.fulfill({ status: 201, json: workspace });
  });
  await page.route("**/api/workspaces/new/*", (route) =>
    route.fulfill({ json: list([]) }),
  );
  await page.goto("/");
  const create = page.getByRole("button", { name: "Create workspace" });
  await page.getByLabel("Workspace name").fill(workspace.name);
  await create.click();
  await expect(page.getByRole("alert")).toContainText("connection");
  await create.click();
  await expect(page.getByRole("alert")).toContainText("Too many requests");
  await create.click();
  await expect(page.getByRole("button", { name: "Create code" })).toBeVisible();
  expect(attempts).toBe(3);
});

test("W2 responsive directory, translations and keyboard-accessible controls", async ({
  page,
}) => {
  await session(page);
  const member = {
    ...identity,
    displayName: "Длинноеимя".repeat(10),
    role: "member",
  };
  await page.route("**/api/workspaces/atlas/members*", (route) =>
    route.fulfill({ json: list([member]) }),
  );
  await page.goto("/w/atlas/settings");
  await page.getByLabel("Language").selectOption("ru");
  await expect(page.getByText(member.displayName)).toBeVisible();
  await expect(page.getByRole("heading", { name: "Команда" })).toBeVisible();
  for (const width of [1280, 768, 360]) {
    await page.setViewportSize({ width, height: 800 });
    expect(
      await page.evaluate(() => document.documentElement.scrollWidth),
    ).toBe(width);
  }
  const results = await new AxeBuilder({ page })
    .withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa"])
    .analyze();
  expect(
    results.violations.map(({ id, nodes }) => ({
      id,
      targets: nodes.map((n) => n.target),
    })),
  ).toEqual([]);
  await page.getByLabel("Язык").selectOption("uz");
  await expect(page.getByRole("heading", { name: "Jamoa" })).toBeVisible();
});
