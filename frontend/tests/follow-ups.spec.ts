import { expect, test, type Page } from "@playwright/test";
import AxeBuilder from "@axe-core/playwright";

const workspace = {
  id: "atlas",
  name: "Atlas",
  role: "owner",
  zone: "Asia/Tashkent",
  currency: "UZS",
};
const owner = {
  userId: "alice",
  displayName: "Alice",
  role: "owner",
  email: "alice@example.test",
};
const day = "2026-12-15";
const deal = {
  id: "unquoted",
  title: "Reading nook",
  contact: { id: "malika", name: "Malika" },
};
const stages = ["new", "contacted", "negotiation", "won", "lost"].map(
  (key, sortOrder) => ({
    id: key,
    key,
    outcome: sortOrder < 3 ? "open" : key,
    sortOrder,
  }),
);
const list = (items: unknown[]) => ({ items, nextCursor: null });

function task(
  id: string,
  title: string,
  dueAt: string,
  bucket: string,
  assigneeId: string | null = owner.userId,
) {
  return {
    id,
    title,
    dueAt,
    bucket: bucket as string | null,
    assigneeId,
    state: "pending",
    version: 1,
    dealId: null as string | null,
    dealTitle: null as string | null,
    createdAt: day + "T04:00:00Z",
    completedAt: null as string | null,
    cancelledAt: null as string | null,
  };
}

async function mock(page: Page) {
  const tasks = [
    task("overdue", "Send measurements", day + "T04:59:00Z", "overdue"),
    task("today", "Check dimensions", day + "T05:00:00Z", "today"),
    task("upcoming", "Prepare sample", day + "T19:00:00Z", "upcoming", null),
    task("later", "Follow up after delivery", "2026-12-22T19:00:00Z", "later"),
  ];
  const writes: unknown[] = [];
  await page.route("**/api/**", async (route) => {
    const { pathname, searchParams: filters } = new URL(route.request().url());
    const method = route.request().method();
    const input = ["PATCH", "POST"].includes(method)
      ? route.request().postDataJSON()
      : null;
    if (pathname.endsWith("/auth/me")) return route.fulfill({ json: owner });
    if (pathname.endsWith("/auth/csrf"))
      return route.fulfill({ json: { token: "test" } });
    if (pathname === "/api/workspaces")
      return route.fulfill({ json: list([workspace]) });
    const resource = pathname.replace("/api/workspaces/atlas/", "");
    if (resource === "members") return route.fulfill({ json: list([owner]) });
    if (resource === "stages") return route.fulfill({ json: stages });
    if (resource === "deals") {
      const unassigned = filters.get("assigneeId") === "unassigned";
      return route.fulfill({
        json: {
          ...list(unassigned ? [] : [{ ...deal, closedAt: null }]),
          stageCounts: [],
        },
      });
    }
    const assigned = filters.get("assigneeId");
    const matching = tasks.filter(
      (item) =>
        !assigned ||
        item.assigneeId === (assigned === "unassigned" ? null : assigned),
    );
    if (resource === "dashboard") {
      const unassigned = assigned === "unassigned";
      const count = (bucket: string) =>
        matching.filter(
          (item) => item.bucket === bucket && item.state === "pending",
        ).length;
      return route.fulfill({
        json: {
          asOf: day + "T05:00:00Z",
          zone: "Asia/Tashkent",
          stageCounts: {
            new: unassigned ? 0 : 1,
            contacted: 0,
            negotiation: unassigned ? 0 : 1,
            won: unassigned ? 0 : 1,
            lost: unassigned ? 0 : 1,
          },
          openCount: unassigned ? 0 : 2,
          openValue: unassigned ? "0.00" : "1200000.00",
          unquotedCount: unassigned ? 0 : 1,
          wonCount: unassigned ? 0 : 1,
          wonValue: unassigned ? "0.00" : "800000.00",
          missingFollowUpCount: unassigned ? 0 : 1,
          overdueCount: count("overdue"),
          todayCount: count("today"),
          upcomingCount: count("upcoming"),
        },
      });
    }
    if (resource === "tasks" && method === "GET") {
      const selected = matching.filter(
        (item) =>
          (!filters.has("bucket") || item.bucket === filters.get("bucket")) &&
          (!filters.has("state") || item.state === filters.get("state")) &&
          (!filters.has("dealId") || item.dealId === filters.get("dealId")),
      );
      return route.fulfill({ json: list(selected) });
    }
    if (resource === "tasks" && method === "POST") {
      writes.push(input);
      const created = {
        ...task("created", input.title, input.dueAt, "today"),
        dealId: input.dealId ?? null,
        dealTitle: input.dealId ? deal.title : null,
        assigneeId: "assigneeId" in input ? input.assigneeId : owner.userId,
      };
      tasks.push(created);
      return route.fulfill({ status: 201, json: created });
    }
    const existing = tasks.find(({ id }) => resource === "tasks/" + id);
    if (existing && method === "PATCH") {
      writes.push(input);
      expect(input.version).toBe(existing.version);
      Object.assign(existing, input, { version: existing.version + 1 });
      if (input.dueAt) existing.bucket = "today";
      if (input.state) {
        existing.bucket = null;
        const field =
          input.state === "cancelled" ? "cancelledAt" : "completedAt";
        existing[field] = day + "T05:00:00Z";
      }
      return route.fulfill({ json: existing });
    }
    return route.fulfill({ status: 404, json: { code: "not_found" } });
  });
  return { writes };
}

test("T1 creates workspace-local due times, reschedules, completes and keeps history", async ({
  page,
}) => {
  const { writes } = await mock(page);
  await page.setViewportSize({ width: 360, height: 800 });
  await page.goto("/w/atlas/tasks");
  await expect(
    page.getByRole("heading", { name: "Tasks", exact: true }),
  ).toBeVisible();
  await page.getByRole("button", { name: "Add task" }).click();
  const form = page.getByRole("dialog", { name: "Add task" });
  await form.getByLabel("Task title").fill("Review delivery");
  await form.getByLabel("Due date and time").fill(day + "T15:00");
  await form.getByRole("button", { name: "Save task" }).click();
  await expect(
    page.getByText("Review delivery", { exact: true }),
  ).toBeVisible();
  expect(writes).toEqual([
    { title: "Review delivery", dueAt: day + "T10:00:00.000Z" },
  ]);

  const overdue = page
    .getByRole("article")
    .filter({ hasText: "Send measurements" });
  await overdue.getByRole("button", { name: "Edit task" }).click();
  const edit = page.getByRole("dialog", { name: "Edit task" });
  await expect(edit.getByLabel("Due date and time")).toHaveValue(
    day + "T09:59",
  );
  await edit.getByLabel("Due date and time").fill(day + "T15:00");
  await edit.getByRole("button", { name: "Save task" }).click();
  const today = page.getByRole("region", { name: "Due today", exact: true });
  await expect(
    today.getByText("Send measurements", { exact: true }),
  ).toBeVisible();
  const moved = today
    .getByRole("article")
    .filter({ hasText: "Send measurements" });
  await moved.getByRole("button", { name: "Complete" }).click();
  await expect(moved).toHaveCount(0);
  await page
    .getByRole("combobox", { name: "Task status" })
    .selectOption("completed");
  const completed = page
    .getByRole("article")
    .filter({ hasText: "Send measurements" });
  await expect(completed.getByText("Completed", { exact: true })).toBeVisible();
  await expect(completed.getByRole("button", { name: "Complete" })).toHaveCount(
    0,
  );
  expect(writes).toEqual([
    { title: "Review delivery", dueAt: day + "T10:00:00.000Z" },
    { version: 1, dueAt: day + "T10:00:00.000Z" },
    { version: 2, state: "completed" },
  ]);
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(
    360,
  );
});

test("T2 and M1 display server totals and queue boundaries and apply the assignee filter", async ({
  page,
}) => {
  await mock(page);
  await page.goto("/w/atlas/today");
  await expect(
    page.getByRole("heading", { name: "Today", exact: true }),
  ).toBeVisible();
  await expect(
    page.getByRole("region", { name: "Open deals", exact: true }),
  ).toContainText("1,200,000 UZS");
  await expect(
    page.getByRole("region", { name: "Open deals", exact: true }),
  ).toContainText("Unquoted: 1");
  await expect(
    page.getByRole("region", { name: "Won deals", exact: true }),
  ).toContainText("800,000 UZS");
  await expect(
    page.getByRole("region", { name: "Overdue", exact: true }),
  ).toContainText("Send measurements");
  await expect(
    page.getByRole("region", { name: "Due today", exact: true }),
  ).toContainText("Check dimensions");
  await expect(
    page.getByRole("region", { name: "Upcoming", exact: true }),
  ).toContainText("Prepare sample");
  await expect(page.getByText("Follow up after delivery")).toHaveCount(0);
  await expect(
    page.getByRole("region", { name: "Missing follow-up" }),
  ).toContainText("Reading nook");

  await page
    .getByRole("combobox", { name: "Assignee" })
    .selectOption("unassigned");
  await expect(
    page.getByRole("region", { name: "Open deals", exact: true }),
  ).toContainText("0 UZS");
  await expect(
    page.getByRole("region", { name: "Upcoming", exact: true }),
  ).toContainText("Prepare sample");
  await expect(page.getByText("Check dimensions")).toHaveCount(0);
  await expect(page.getByText("Reading nook")).toHaveCount(0);
  await page.setViewportSize({ width: 360, height: 800 });
  await page.getByRole("combobox", { name: "Language" }).selectOption("uz");
  await expect(
    page.getByRole("heading", { name: "Bugun", exact: true }),
  ).toBeVisible();
  const { violations } = await new AxeBuilder({ page })
    .withTags(["wcag2a", "wcag2aa", "wcag21a", "wcag21aa"])
    .analyze();
  expect(violations.map(({ id }) => id)).toEqual([]);
});
