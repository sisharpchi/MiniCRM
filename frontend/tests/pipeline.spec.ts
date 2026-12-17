import { expect, test, type Page } from "@playwright/test";
import AxeBuilder from "@axe-core/playwright";

const stageKeys = ["new", "contacted", "negotiation", "won", "lost"];
const stages = stageKeys.map((key, sortOrder) => ({
  id: key,
  key,
  sortOrder,
  outcome: sortOrder < 3 ? "open" : key,
}));
const contact = { id: "contact", name: "Малика Каримова" };
const member = { userId: "pilot", displayName: "O‘ktam", role: "owner" };
const workspace = {
  id: "atlas",
  name: "Atlas Studio",
  zone: "Asia/Tashkent",
  currency: "UZS",
  role: "owner",
};
const list = (items: unknown[]) => ({ items, nextCursor: null });

function makeDeal(id: string, title: string, value: string | null) {
  return {
    id, title, value, contact, source: "manual",
    stageId: "new", version: 1, assigneeId: null as string | null,
    pendingTaskCount: 0, nextTask: null, lossReason: null,
    closedAt: null as string | null, updatedAt: "2026-12-15T10:30:00Z",
    replyEligible: false,
  };
}

async function api(page: Page) {
  const deals = [
    makeDeal("oak", "Oak desk", "9999999999999999.99"),
    { ...makeDeal("studio", "Studio fit-out", "0.00"), pendingTaskCount: 2 },
    makeDeal("reading", "Reading nook", null),
  ];
  const moves: unknown[] = [];
  let stale = false;
  await page.route("**/api/**", async (route) => {
    const { pathname, searchParams } = new URL(route.request().url());
    const method = route.request().method();
    const body = ["POST", "PUT", "PATCH"].includes(method)
      ? route.request().postDataJSON()
      : null;
    if (pathname === "/api/auth/me")
      return route.fulfill({ json: { ...member, email: "sales@example.test" } });
    if (pathname === "/api/auth/csrf") return route.fulfill({ json: { token: "test" } });
    if (pathname === "/api/workspaces")
      return route.fulfill({ json: list([workspace, { ...workspace, id: "bravo", name: "Bravo" }]) });
    const resource = pathname.replace(/^\/api\/workspaces\/(atlas|bravo)\//, "");
    if (resource === "stages") return route.fulfill({ json: stages });
    if (resource === "members") return route.fulfill({ json: list([member]) });
    if (resource === "invites") return route.fulfill({ json: list([]) });
    if (resource === "contacts") return route.fulfill({ json: list([contact]) });
    if (resource === "deals" && method === "GET") {
      const stage = searchParams.get("stageId");
      const term = searchParams.get("q")?.toLowerCase();
      const matching = pathname.includes("/bravo/") ? [] : deals.filter((deal) =>
        (!stage || deal.stageId === stage) &&
        (!term || (deal.title + " " + deal.contact.name).toLowerCase().includes(term)),
      );
      return route.fulfill({ json: {
        ...list(matching),
        stageCounts: stages.map(({ id }) => {
          const members = matching.filter((deal) => deal.stageId === id);
          return {
            stageId: id, count: members.length,
            knownValue: members.find((deal) => deal.value)?.value ?? "0.00",
            unquotedCount: members.filter((deal) => deal.value === null).length,
          };
        }),
      } });
    }
    if (resource === "deals" && method === "POST") {
      expect(route.request().headers()["x-csrf-token"]).toBe("test");
      expect(body).toMatchObject({ contactId: contact.id, assigneeId: member.userId, value: null });
      const deal = { ...makeDeal("created", body.title, body.value), assigneeId: body.assigneeId };
      deals.push(deal);
      return route.fulfill({ status: 201, json: deal });
    }
    const id = resource.split("/")[1];
    const deal = deals.find((item) => item.id === id);
    if (deal && resource === `deals/${id}` && method === "GET")
      return route.fulfill({ json: deal });
    if (deal && resource === `deals/${id}/stage` && method === "PATCH") {
      moves.push(body);
      if (stale) {
        stale = false;
        deal.stageId = "negotiation";
        deal.version += 1;
        return route.fulfill({ status: 409, json: { code: "stale_version" } });
      }
      expect(body.version).toBe(deal.version);
      deal.stageId = body.stageId;
      deal.version += 1;
      let cancelledTaskCount = 0;
      if (["won", "lost"].includes(deal.stageId)) {
        expect(body.confirmClose).toBe(true);
        expect(deal.closedAt).toBeNull();
        deal.closedAt = "2026-12-15T11:30:00Z";
        cancelledTaskCount = deal.pendingTaskCount;
        deal.pendingTaskCount = 0;
      }
      return route.fulfill({ json: { deal, cancelledTaskCount } });
    }
    return route.fulfill({ status: 404, json: { code: "missing" } });
  });
  return { moves, makeStale: () => { stale = true; } };
}

test("D1 creates an assigned unquoted deal and preserves exact decimal amounts", async ({ page }) => {
  await api(page);
  await page.goto("/w/atlas/pipeline");
  await expect(page.getByRole("heading", { name: "Pipeline" })).toBeVisible();
  await expect(page.getByRole("link", { name: "Oak desk" }).locator("..")).toContainText(/9[\s,]999[\s,]999[\s,]999[\s,]999[\s,]999\.99 UZS/);
  await page.getByRole("button", { name: "Add deal" }).click();
  const form = page.getByRole("dialog", { name: "Add deal" });
  await form.getByLabel("Contact", { exact: true }).selectOption(contact.id);
  await form.getByLabel("Deal title").fill("Pocket shelves");
  await form.getByLabel("Assignee").selectOption(member.userId);
  await form.getByLabel("Quote (UZS)").fill("12.345");
  await form.getByRole("button", { name: "Save deal" }).click();
  await expect(form.getByRole("alert")).toContainText("two decimal places");
  await form.getByLabel("Quote (UZS)").clear();
  await form.getByRole("button", { name: "Save deal" }).click();
  await expect(page.getByRole("heading", { name: "Pocket shelves" })).toBeVisible();
  await expect(page.getByText("Unquoted", { exact: true })).toBeVisible();
  await expect(page.getByText(member.displayName, { exact: true })).toBeVisible();
});

test("D2 desktop drag and mobile keyboard movement persist", async ({ page }) => {
  await api(page);
  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto("/w/atlas/pipeline");
  const lane = (name: string) => page.getByRole("region", { name, exact: true });
  await lane("New").getByRole("link", { name: "Oak desk" }).dragTo(lane("Contacted").getByRole("heading"));
  await expect(lane("Contacted").getByRole("link", { name: "Oak desk" })).toBeVisible();
  await page.setViewportSize({ width: 360, height: 800 });
  await page.reload();
  const move = page.getByRole("combobox", { name: "Move Studio fit-out" });
  await move.focus();
  await move.press("ArrowDown");
  await move.press("Enter");
  await expect(lane("Contacted").getByRole("link", { name: "Studio fit-out" })).toBeVisible();
  await page.reload();
  await expect(lane("Contacted").getByRole("link", { name: "Oak desk" })).toBeVisible();
  await expect(lane("Contacted").getByRole("link", { name: "Studio fit-out" })).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(360);
});

test("D2 requires a known amount and separate confirmation, then keeps the closed history", async ({ page }) => {
  const { moves } = await api(page);
  await page.goto("/w/atlas/pipeline");
  await page.getByRole("combobox", { name: "Move Reading nook" }).selectOption("won");
  await expect(page.getByRole("alert")).toContainText("Enter a quote");
  expect(moves).toHaveLength(0);

  const move = page.getByRole("combobox", { name: "Move Studio fit-out" });
  await move.selectOption("won");
  const confirmation = page.getByRole("dialog", { name: "Confirm Won" });
  await expect(confirmation).toContainText("0 UZS");
  await expect(confirmation).toContainText("Pending tasks: 2");
  await page.keyboard.press("Escape");
  await expect(confirmation).toHaveCount(0);
  await expect(move).toBeFocused();
  expect(moves).toHaveLength(0);
  await move.selectOption("won");
  await confirmation.getByRole("button", { name: "Confirm Won" }).click();
  await expect(page.getByRole("status").filter({ hasText: "Tasks cancelled: 2" })).toBeVisible();
  await page.getByRole("region", { name: "Won", exact: true }).getByRole("link", { name: "Studio fit-out" }).click();
  await expect(page.getByRole("heading", { name: "Studio fit-out" })).toBeVisible();
  await expect(page.getByRole("combobox", { name: "Move Studio fit-out" })).toHaveCount(0);
  expect(moves).toEqual([{ stageId: "won", version: 1, confirmClose: true }]);
});

test("D3 shows a colleague’s change before a fresh action and drops a late workspace response", async ({ page }) => {
  const { makeStale, moves } = await api(page);
  await page.goto("/w/atlas/pipeline");
  makeStale();
  await page.getByRole("combobox", { name: "Move Oak desk" }).selectOption("contacted");
  await expect(page.getByRole("alert")).toContainText("Review the latest version");
  const negotiation = page.getByRole("region", { name: "Negotiation", exact: true });
  await expect(negotiation.getByRole("link", { name: "Oak desk" })).toBeVisible();
  expect(moves).toHaveLength(1);
  await negotiation.getByRole("combobox", { name: "Move Oak desk" }).selectOption("contacted");
  await expect(page.getByRole("region", { name: "Contacted", exact: true }).getByRole("link", { name: "Oak desk" })).toBeVisible();
  expect(moves).toEqual([{ stageId: "contacted", version: 1 }, { stageId: "contacted", version: 2 }]);

  let release!: () => void;
  const delay = new Promise<void>((resolve) => { release = resolve; });
  await page.route("**/atlas/deals?q=late", async (route) => {
    await delay;
    await route.fulfill({ json: { ...list([makeDeal("late", "Atlas secret", null)]), stageCounts: [] } });
  });
  const started = page.waitForRequest("**/atlas/deals?q=late");
  await page.getByRole("searchbox", { name: "Search deals or contacts" }).fill("late");
  await started;
  await page.getByRole("combobox", { name: "Workspace", exact: true }).selectOption("bravo");
  await page.getByRole("link", { name: "Pipeline" }).click();
  release();
  await expect(page.getByRole("heading", { name: "Pipeline" })).toBeVisible();
  await expect(page.getByText("Atlas secret")).toHaveCount(0);
});

test("Pipeline uses an isolated board scroller and localizes the mobile list", async ({ page }) => {
  await api(page);
  await page.goto("/w/atlas/pipeline");
  await expect(page.getByRole("heading", { name: "Pipeline" })).toBeVisible();
  for (const width of [1440, 1280, 768, 360]) {
    await page.setViewportSize({ width, height: 800 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(width);
    const board = page.getByTestId("pipeline-lanes");
    if (width === 768) expect(await board.evaluate((element) => element.scrollWidth > element.clientWidth)).toBe(true);
  }
  await page.getByLabel("Language").selectOption("ru");
  await expect(page.getByRole("heading", { name: "Воронка" })).toBeVisible();
  await expect(page.getByRole("button", { name: "Список" })).toHaveAttribute("aria-pressed", "true");
  const { violations } = await new AxeBuilder({ page }).withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa"]).analyze();
  expect(violations.map(({ id, nodes }) => ({ id, nodes: nodes.map((node) => node.target) }))).toEqual([]);
  await page.getByLabel("Язык").selectOption("uz");
  await expect(page.getByRole("heading", { name: "Savdo jarayoni" })).toBeVisible();
});
